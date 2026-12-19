using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

using Legacinator.Core;

using IniParser;
using IniParser.Exceptions;
using IniParser.Model;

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
        if (Devcon.FindInDeviceClassByHardwareId(DeviceClassIds.System,
                Constants.ViGemBusVersion1_14HardwareId))
        {
            ResultsPanel.Children.Add(CreateNewTile("Deprecated ViGEmBus (pre-Gen1) Driver found",
                ViGEmBusPreGen1OnClicked));
        }

        //
        // Scan for ViGEmBus Gen1 and check version
        // 
        foreach (string instanceId in FindBusInstances(Constants.ViGemBusVersion1_16HardwareId))
        {
            try
            {
                PnPDevice bus = PnPDevice.GetDeviceByInstanceId(instanceId, DeviceLocationFlags.Phantom);
                if (IsOutdatedGen1(bus, out Version driverVersion))
                {
                    ResultsPanel.Children.Add(CreateNewTile($"Outdated ViGEmBus (Gen1) Driver found (v{driverVersion})",
                        ViGEmBusGen1OutdatedOnClicked));
                    break;
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error during ViGEmBus Gen1 detection for {Instance}", instanceId);
            }
        }

        //
        // Look for HP Fork of ViGEmBus (v1.14.x) virtual device
        // 
        if (Devcon.FindInDeviceClassByHardwareId(DeviceClassIds.System,
                Constants.ViGEmBusHPForkHardwareId))
        {
            ResultsPanel.Children.Add(CreateNewTile("HP Fork of ViGEmBus Driver found", HPForkViGEmBusOnClicked));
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
                    ResultsPanel.Children.Add(CreateNewTile($"Repair corrupted {Path.GetFileName(path)}",
                        () => RepairUpdater(() => RestoreViGEmBusConfig(path)), true));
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
                        }
                    }
                }

                if (_isInUpdaterMode)
                {
                    QueueAction(FixConfigs);
                }
                else
                {
                    ResultsPanel.Children.Add(CreateNewTile("Outdated ViGEmBus Updater Configuration found",
                        () => RepairUpdater(FixConfigs), true));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during ViGEmBus updater config file search");
        }

        Log.Logger.Information("Done");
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
        data = new FileIniDataParser().ReadFile(path, new UTF8Encoding(false));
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
            // Only replace the specific file if it is still corrupt.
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
    }

    private static void HPForkViGEmBusOnClicked()
    {
        Process.Start(Constants.HPForkSolutionUri);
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

    private async void ViGEmBusGen1OutdatedOnClicked()
    {
        await RemoveDevicesAsync(() => FindBusInstances(Constants.ViGemBusVersion1_16HardwareId),
            Constants.ViGEmBusInfName, "ViGEmBus.sys", device => IsOutdatedGen1(device, out _));
    }

    private async void ViGEmBusPreGen1OnClicked()
    {
        await RemoveDevicesAsync(() => FindBusInstances(Constants.ViGemBusVersion1_14HardwareId),
            Constants.ViGEmBusInfName, "ViGEmBus.sys",
            device => string.Equals(device.GetProperty<string[]>(DevicePropertyKey.Device_HardwareIds)?.FirstOrDefault(),
                Constants.ViGemBusVersion1_14HardwareId, StringComparison.OrdinalIgnoreCase));
    }
}
