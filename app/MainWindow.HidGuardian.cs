using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Legacinator.Core;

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

        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
        AddHardwareIdMatches(ids, DeviceClassIds.System, Constants.HidGuardianHardwareId, false);
        bool filter = HasHidGuardianFilter();
        if (filter || ids.Count > 0)
        {
            if (filter) ids.Add("HID class upper filter");
            AddDriver("HidGuardian", filter ? "Legacy HID class filter" : "Legacy device driver",
                HidGuardianOnClicked, ids, filter ? FindingKind.Critical : FindingKind.Warning);
        }

        Log.Logger.Information("Done");
    }

    private async Task HidGuardianOnClicked()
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
                Log.Information("Verified HidGuardian is absent from the HID upper filters");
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
