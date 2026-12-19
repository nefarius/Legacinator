using System;
using System.Collections.Generic;
using System.Linq;

using Nefarius.Utilities.DeviceManagement.PnP;

using Serilog;

namespace Legacinator;

public partial class MainWindow
{
    //
    // Look for HidGuardian virtual device
    // 
    private void DetectHidGuardian()
    {
        Log.Logger.Information("Running HidGuardian detection");

        if (Devcon.FindInDeviceClassByHardwareId(DeviceClassIds.System, Constants.HidGuardianHardwareId))
        {
            ResultsPanel.Children.Add(CreateNewTile("HidGuardian is installed", HidGuardianOnClicked));
        }

        if (HasHidGuardianFilter())
        {
            ResultsPanel.Children.Add(CreateNewTile("Partial HidGuardian installation found", HidGuardianOnClicked,
                true));
        }

        Log.Logger.Information("Done");
    }

    private async void HidGuardianOnClicked()
    {
        await RemoveDevicesAsync(() =>
        {
            HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
            AddHardwareIdMatches(ids, DeviceClassIds.System, Constants.HidGuardianHardwareId, false);
            return ids;
        }, Constants.HidGuardianInfName, "HidGuardian.sys",
            device => string.Equals(device.GetProperty<string[]>(DevicePropertyKey.Device_HardwareIds)?.FirstOrDefault(),
                Constants.HidGuardianHardwareId, StringComparison.OrdinalIgnoreCase),
            EnsureHidGuardianFilterRemoved);
    }

    private static bool HasHidGuardianFilter()
    {
        return DeviceClassFilters.GetUpper(DeviceClassIds.HumanInterfaceDevices)?
            .Contains("HidGuardian", StringComparer.OrdinalIgnoreCase) ?? false;
    }

    private static bool EnsureHidGuardianFilterRemoved()
    {
        try
        {
            DeviceClassFilters.RemoveUpper(DeviceClassIds.HumanInterfaceDevices, "HidGuardian");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "HidGuardian filter removal failed, checking the current filter list");
        }

        try
        {
            if (!HasHidGuardianFilter())
            {
                return true;
            }

            Log.Error("HidGuardian is still registered as an upper filter");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unable to verify the HID upper filters");
        }

        return false;
    }
}
