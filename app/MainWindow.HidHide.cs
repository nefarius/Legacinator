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

using Nefarius.Drivers.HidHide;
using Nefarius.Utilities.DeviceManagement.PnP;

using Serilog;

namespace Legacinator;

public partial class MainWindow
{
    private void DetectHidHide()
    {
        Log.Logger.Information("Running HidHide detection");

        //
        // Scan for HidHide and check version
        // 
        if (Devcon.FindInDeviceClassByHardwareId(DeviceClassIds.System, Constants.HidHideHardwareId,
                out IEnumerable<string> hhInstances))
        {
            try
            {
                PnPDevice virtualDevice =
                    PnPDevice.GetDeviceByInstanceId(hhInstances.First(), DeviceLocationFlags.Phantom);

                string hardwareId = virtualDevice.GetProperty<string[]>(DevicePropertyKey.Device_HardwareIds).ToList()
                    .First();
                Version driverVersion = new(virtualDevice.GetProperty<string>(DevicePropertyKey.Device_DriverVersion));

                if (hardwareId.Equals(Constants.HidHideHardwareId, StringComparison.OrdinalIgnoreCase)
                    && DriverVersionRules.IsOlderThan(driverVersion, Constants.HidHideDriverVersionLatest))
                {
                    AddLink("HidHide", $"Outdated driver · installed v{driverVersion}", "Get update",
                        Constants.HidHideReleasesUri);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error during HidHide detection");
                AddInspectionWarning("HidHide");
            }
        }

        //
        // Check for old update server URL in updater agent config file
        //

        try
        {
            using RegistryKey hhRegKey = Registry.LocalMachine.OpenSubKey(Constants.HidHideRegistryPartialKey);

            if (hhRegKey is not null)
            {
                string installPath = hhRegKey.GetValue("Path") as string;

                if (!string.IsNullOrEmpty(installPath) && Directory.Exists(installPath))
                {
                    string updaterIniFilePath = Path.Combine(installPath, Constants.HidHideUpdaterConfigFileName);

                    if (File.Exists(updaterIniFilePath))
                    {
                        FileIniDataParser parser = new();
                        IniData data = parser.ReadFile(updaterIniFilePath, new UTF8Encoding(false));

                        string updaterUrl = data["General"]["URL"];

                        if (!string.Equals(updaterUrl, Constants.HidHideUpdaterNewUrl, StringComparison.OrdinalIgnoreCase))
                        {
                            if (!_isInUpdaterMode)
                            {
                                AddRepair("HidHide", "Outdated updater configuration", FixHidHideUpdaterUrlOutdated,
                                    new[] { updaterIniFilePath });
                            }

                            QueueAction(FixHidHideUpdaterUrlOutdated);
                        }
                    }
                }
            }
        }
        catch (ParsingException)
        {
            Log.Warning("HidHide updater config file corrupt");

            AddRepair("HidHide", "Corrupt updater configuration", RestoreHidHideConfig);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during HidHide updater config file search");
            AddInspectionWarning("HidHide");
        }

        HidHideControlService hh = new();
        if (hh.IsInstalled)
        {
            ReadHidHideList("Application list", () => hh.ApplicationPaths, hh.RemoveApplicationPath,
                hh.ClearApplicationsList);
            ReadHidHideList("Hidden devices", () => hh.BlockedInstanceIds, hh.RemoveBlockedInstanceId,
                hh.ClearBlockedInstancesList);
        }
    }

    private void ReadHidHideList(string title, Func<IEnumerable<string>> read, Action<string> remove, Action clear)
    {
        try
        {
            string[] values = read().ToArray();
            if (values.Length == 0) return;

            ScanRow row = new("HidHide", title, FindingKind.Maintenance, null, null, values);
            row.Remove = selected => Task.Run(() =>
            {
                if (!row.CanRemove(read(), selected))
                {
                    throw new InvalidOperationException("The HidHide list changed. Review the refreshed entries.");
                }

                foreach (string item in selected) remove(item);
                if (read().Intersect(selected, StringComparer.OrdinalIgnoreCase).Any())
                {
                    throw new InvalidOperationException("Some entries remain in the HidHide list.");
                }
            });
            _rows.Add(row);
        }
        catch (Exception ex)
        {
            _inspectionIncomplete = true;
            Log.Error(ex, "Unable to read HidHide {List}", title);
            _rows.Add(new ScanRow("HidHide", $"{title} could not be read", FindingKind.Critical,
                "Reset list", () => Task.Run(() =>
                {
                    try
                    {
                        read().ToArray();
                    }
                    catch (Exception readError)
                    {
                        Log.Warning(readError, "Resetting unreadable HidHide {List}", title);
                        clear();
                        return;
                    }

                    throw new InvalidOperationException("This list can now be read. Review it before removing entries.");
                }),
                confirmation: $"Clear the entire HidHide list ({title})? Its contents could not be read. " +
                    "This also removes entries created by other applications."));
        }
    }

    private static void RestoreHidHideConfig()
    {
        Log.Information($"{nameof(RestoreHidHideConfig)} invoked");

        using RegistryKey hhRegKey = Registry.LocalMachine.OpenSubKey(Constants.HidHideRegistryPartialKey);

        string installPath = hhRegKey!.GetValue("Path") as string;

        string updaterIniFilePath = Path.Combine(installPath!, Constants.HidHideUpdaterConfigFileName);

        // Recheck before replacing settings, including during an unattended repair.
        try
        {
            using StreamReader reader = new(updaterIniFilePath, new UTF8Encoding(false));
            new FileIniDataParser().ReadData(reader);
            return;
        }
        catch (ParsingException)
        {
            string backup = $"{updaterIniFilePath}.{Guid.NewGuid():N}.bak";
            File.Copy(updaterIniFilePath, backup);
            Log.Information("Backed up corrupt HidHide configuration to {Backup}", backup);
        }

        const string healthyIniContent = $$"""
                                           [General]
                                           Flags = PerMachine
                                           AppDir = C:\Program Files\Nefarius Software Solutions\HidHide\
                                           ApplicationName = HidHide
                                           CompanyName = Nefarius Software Solutions e.U.
                                           ApplicationVersion = 1.2.128
                                           DefaultCommandLine = /checknow
                                           CheckFrequency = 2
                                           DownloadsFolder = C:\ProgramData\Nefarius Software Solutions e.U.\HidHide\updates\
                                           ID = {8822CC70-E2A5-4CB7-8F14-E27101150A1D}
                                           URL = {{Constants.HidHideUpdaterNewUrl}}
                                           """;

        using MemoryStream healthyIniContentStream = new(Encoding.UTF8.GetBytes(healthyIniContent));
        using StreamReader streamReader = new(healthyIniContentStream);

        FileIniDataParser parser = new();
        IniData data = parser.ReadData(streamReader);

        parser.WriteFile(updaterIniFilePath, data, new UTF8Encoding(false));
        Log.Information("Restored HidHide updater configuration at {Path}", updaterIniFilePath);
    }

    private static void FixHidHideUpdaterUrlOutdated()
    {
        using RegistryKey hhRegKey = Registry.LocalMachine.OpenSubKey(Constants.HidHideRegistryPartialKey);

        string installPath = hhRegKey!.GetValue("Path") as string;

        string updaterIniFilePath = Path.Combine(installPath!, Constants.HidHideUpdaterConfigFileName);

        FileIniDataParser parser = new();
        IniData data = parser.ReadFile(updaterIniFilePath, new UTF8Encoding(false));

        data["General"]["URL"] = Constants.HidHideUpdaterNewUrl;
        parser.WriteFile(updaterIniFilePath, data, new UTF8Encoding(false));
        Log.Information("Updated HidHide updater configuration at {Path}", updaterIniFilePath);
    }
}
