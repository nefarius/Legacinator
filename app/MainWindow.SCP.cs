using System;
using System.Collections.Generic;

using Nefarius.Utilities.DeviceManagement.PnP;

using Serilog;

namespace Legacinator;

public partial class MainWindow
{
    private void DetectScpComponents()
    {
        Log.Logger.Information("Running SCP detection");
        
        //
        // Look for SCP DS3 drivers
        // 
        if (Devcon.FindByInterfaceGuid(Constants.ScpToolkitDualShock3InterfaceGuid, out _, out _, 0, false))
        {
            ResultsPanel.Children.Add(CreateNewTile("ScpToolkit Drivers for DualShock 3 found", () =>
                RemoveScpDevices(Constants.ScpToolkitDualShock3InterfaceGuid, Constants.ScpDualShock3InfName)));
        }

        //
        // Look for SCP DS4 drivers
        // 
        if (Devcon.FindByInterfaceGuid(Constants.ScpToolkitDualShock4InterfaceGuid, out _, out _, 0, false))
        {
            ResultsPanel.Children.Add(CreateNewTile("ScpToolkit Drivers for DualShock 4 found", () =>
                RemoveScpDevices(Constants.ScpToolkitDualShock4InterfaceGuid, Constants.ScpDualShock4InfName)));
        }

        //
        // Look for SCP BTH drivers
        // 
        if (Devcon.FindByInterfaceGuid(Constants.ScpToolkitBluetoothDongleInterfaceGuid, out _, out _, 0, false))
        {
            ResultsPanel.Children.Add(CreateNewTile("ScpToolkit Drivers for Bluetooth Host found", () =>
                RemoveScpDevices(Constants.ScpToolkitBluetoothDongleInterfaceGuid, Constants.ScpBluetoothInfName)));
        }

        //
        // Look for SCPVBus
        // 
        if (Devcon.FindByInterfaceGuid(Constants.ScpToolkitScpVBusInterfaceGuid, out _, out _, 0, false))
        {
            ResultsPanel.Children.Add(CreateNewTile("ScpToolkit Virtual Bus Driver found", () =>
                RemoveScpDevices(Constants.ScpToolkitScpVBusInterfaceGuid, Constants.ScpVBusInfName)));
        }
        
        Log.Logger.Information("Done");
    }

    private async void RemoveScpDevices(Guid interfaceId, string packageName)
    {
        IEnumerable<string> FindInstances()
        {
            int index = 0;
            while (Devcon.FindByInterfaceGuid(interfaceId, out _, out string id, index++, false))
            {
                yield return id;
            }
        }

        bool isBus = interfaceId == Constants.ScpToolkitScpVBusInterfaceGuid;
        await RemoveDevicesAsync(FindInstances, packageName, isBus ? "ScpVBus.sys" : null,
            device => isBus || device.GetProperty<Guid>(DevicePropertyKey.Device_ClassGuid) ==
                Constants.ScpToolkitLibusbKDeviceClassGuid);
    }
}
