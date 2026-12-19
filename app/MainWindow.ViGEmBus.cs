using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using IniParser;
using IniParser.Exceptions;
using IniParser.Model;

using Legacinator.Core;

using Microsoft.Win32;

using Nefarius.Utilities.DeviceManagement.PnP;

using Serilog;

namespace Legacinator;

public partial class MainWindow
{
    private void DetectViGEmBus()
    {
        Log.Logger.Information("Running ViGEmBus detection");

        //
        // Look for old ViGEmBus (v1.14.x) virtual device
        // 
        var legacy = FindBusInstances(Constants.ViGemBusVersion1_14HardwareId).ToArray();
        if (legacy.Length > 0)
        {
            AddDriver("ViGEmBus", "Deprecated pre-Gen1 driver", ViGEmBusPreGen1OnClicked, legacy);
        }

        List<string> outdatedDevices = new();
        foreach (string instanceId in FindBusInstances(Constants.ViGemBusVersion1_16HardwareId))
        {
            try
            {
                PnPDevice bus = PnPDevice.GetDeviceByInstanceId(instanceId, DeviceLocationFlags.Phantom);
                if (IsOutdatedGen1(bus, out Version driverVersion))
                {
                    outdatedDevices.Add($"v{driverVersion}   {instanceId}");
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error during ViGEmBus Gen1 detection for {Instance}", instanceId);
                AddInspectionWarning("ViGEmBus");
            }
        }

        if (outdatedDevices.Count > 0)
        {
            AddDriver("ViGEmBus", $"Outdated Gen1 driver · latest v{Constants.ViGEmBusVersionLatest}",
                ViGEmBusGen1OutdatedOnClicked, outdatedDevices);
        }

        //
        // Look for HP Fork of ViGEmBus (v1.14.x) virtual device
        // 
        if (Devcon.FindInDeviceClassByHardwareId(DeviceClassIds.System,
                Constants.ViGEmBusHPForkHardwareId))
        {
            AddLink("ViGEmBus", "HP driver variant", "View guide", Constants.HPForkSolutionUri);
        }

        //
        // Check for old update server URL in updater agent config file
        //

        try
        {
            List<string> outdated = new();
            foreach (string path in FindViGEmBusConfigs())
            {
                try
                {
                    if (NeedsViGEmBusUpdate(path, out _))
                    {
                        outdated.Add(path);
                    }
                }
                catch (ParsingException ex)
                {
                    Log.Warning(ex, "Corrupt ViGEmBus updater file {Path}", path);
                    RegisterViGEmBusRepair($"Corrupt {Path.GetFileName(path)}",
                        () => RestoreViGEmBusConfig(path), new[] { path });
                }
            }

            if (outdated.Count > 0)
            {
                void FixConfigs()
                {
                    foreach (string path in outdated)
                    {
                        if (NeedsViGEmBusUpdate(path, out IniData data))
                        {
                            data["General"]["URL"] = Constants.ViGEmBusUpdaterNewUrl;
                            new FileIniDataParser().WriteFile(path, data, new UTF8Encoding(false));
                            Log.Information("Updated ViGEmBus updater configuration at {Path}", path);
                        }
                    }
                }

                RegisterViGEmBusRepair("Outdated updater configuration", FixConfigs, outdated);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during ViGEmBus updater config file search");
            AddInspectionWarning("ViGEmBus");
        }

        Log.Logger.Information("Done");
    }

    private void RegisterViGEmBusRepair(string title, Action repair, IEnumerable<string> paths)
    {
        if (_isInUpdaterMode)
        {
            QueueAction(repair);
            return;
        }

        AddRepair("ViGEmBus", title, repair, paths);
    }

    private static IEnumerable<string> FindViGEmBusConfigs()
    {
        using RegistryKey view = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using RegistryKey key = view.OpenSubKey(Constants.ViGEmBusRegistryPartialKey);
        if (key?.GetValue("Path") is not string directory || !Directory.Exists(directory))
        {
            yield break;
        }

        foreach (string name in new[] { Constants.ViGEmBusUpdaterConfigFileName, Constants.ViGEmBusOldUpdaterConfigFileName })
        {
            string path = Path.Combine(directory, name);
            if (File.Exists(path))
            {
                yield return path;
            }
        }
    }

    private static bool NeedsViGEmBusUpdate(string path, out IniData data)
    {
        // Open separately so an inaccessible file cannot be mistaken for malformed INI data.
        using StreamReader reader = new(path, new UTF8Encoding(false));
        data = new FileIniDataParser().ReadData(reader);
        return !string.Equals(data["General"]["URL"], Constants.ViGEmBusUpdaterNewUrl, StringComparison.OrdinalIgnoreCase);
    }

    private static void RestoreViGEmBusConfig(string updaterIniFilePath)
    {
        try
        {
            NeedsViGEmBusUpdate(updaterIniFilePath, out _);
            return;
        }
        catch (ParsingException)
        {
            // Keep the original settings recoverable, including for unattended repairs.
            string backup = $"{updaterIniFilePath}.{Guid.NewGuid():N}.bak";
            File.Copy(updaterIniFilePath, backup);
            Log.Information("Backed up corrupt ViGEmBus configuration to {Backup}", backup);
        }

        const string healthyIniContent = $$"""
                                           [General]
                                           Flags=PerMachine
                                           AppDir=C:\Program Files\Nefarius Software Solutions\ViGEm Bus Driver\
                                           ApplicationName=ViGEm Bus Driver
                                           CompanyName=Nefarius Software Solutions e.U.
                                           ApplicationVersion=1.21.442
                                           DefaultCommandLine=/checknow
                                           CheckFrequency=2
                                           DownloadsFolder=C:\ProgramData\Nefarius Software Solutions e.U.\ViGEm Bus Driver\updates\
                                           ID={67175F6C-AA18-43A7-AE60-2FC3FD10BF79}
                                           URL={{Constants.ViGEmBusUpdaterNewUrl}}
                                           """;

        using MemoryStream healthyIniContentStream = new(Encoding.UTF8.GetBytes(healthyIniContent));
        using StreamReader streamReader = new(healthyIniContentStream);

        FileIniDataParser parser = new();
        IniData data = parser.ReadData(streamReader);

        parser.WriteFile(updaterIniFilePath, data, new UTF8Encoding(false));
        Log.Information("Restored ViGEmBus updater configuration at {Path}", updaterIniFilePath);
    }

    private static IEnumerable<string> FindBusInstances(string hardwareId)
    {
        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
        AddHardwareIdMatches(ids, DeviceClassIds.System, hardwareId, false);
        return ids;
    }

    private static bool IsOutdatedGen1(PnPDevice device, out Version version)
    {
        string primaryId = device.GetProperty<string[]>(DevicePropertyKey.Device_HardwareIds)?.FirstOrDefault();
        return LegacyDriver.TryGetDriverVersion(device, out version) &&
            DriverVersionRules.IsOutdatedGen1(primaryId, Constants.ViGemBusVersion1_16HardwareId,
                version, Constants.ViGEmBusVersionLatest);
    }

    private async Task ViGEmBusGen1OutdatedOnClicked()
    {
        await RemoveDevicesAsync(() => FindBusInstances(Constants.ViGemBusVersion1_16HardwareId),
            Constants.ViGEmBusInfName, "ViGEmBus.sys", device => IsOutdatedGen1(device, out _));
    }

    private async Task ViGEmBusPreGen1OnClicked()
    {
        await RemoveDevicesAsync(() => FindBusInstances(Constants.ViGemBusVersion1_14HardwareId),
            Constants.ViGEmBusInfName, "ViGEmBus.sys",
            device => string.Equals(device.GetProperty<string[]>(DevicePropertyKey.Device_HardwareIds)?.FirstOrDefault(),
                Constants.ViGemBusVersion1_14HardwareId, StringComparison.OrdinalIgnoreCase));
    }
}
