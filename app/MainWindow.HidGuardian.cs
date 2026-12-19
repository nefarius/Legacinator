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

        if (DeviceClassFilters.GetUpper(DeviceClassIds.HumanInterfaceDevices)?.Contains("HidGuardian") ?? false)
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
            () => DeviceClassFilters.RemoveUpper(DeviceClassIds.HumanInterfaceDevices, "HidGuardian"));
    }
}
