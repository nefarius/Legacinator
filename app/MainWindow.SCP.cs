using System;
using System.Collections.Generic;
using System.Linq;

using Nefarius.Utilities.DeviceManagement.PnP;

namespace Legacinator;

public partial class MainWindow
{
    private void DetectScpComponents()
    {
        AddScpDriver("DualShock 3", Constants.ScpToolkitDualShock3InterfaceGuid, Constants.ScpDualShock3InfName);
        AddScpDriver("DualShock 4", Constants.ScpToolkitDualShock4InterfaceGuid, Constants.ScpDualShock4InfName);
        AddScpDriver("Bluetooth host", Constants.ScpToolkitBluetoothDongleInterfaceGuid, Constants.ScpBluetoothInfName);
        AddScpDriver("Virtual bus", Constants.ScpToolkitScpVBusInterfaceGuid, Constants.ScpVBusInfName);
    }

    private void AddScpDriver(string title, Guid interfaceId, string packageName)
    {
        IEnumerable<string> FindInstances()
        {
            int index = 0;
            while (Devcon.FindByInterfaceGuid(interfaceId, out _, out string id, index++, false))
            {
                yield return id;
            }
        }

        string[] ids = FindInstances().ToArray();
        if (ids.Length == 0) return;

        bool isBus = interfaceId == Constants.ScpToolkitScpVBusInterfaceGuid;
        AddDriver("ScpToolkit", title + " driver",
            () => RemoveDevicesAsync(FindInstances, packageName, isBus ? "ScpVBus.sys" : null,
                device => isBus || device.GetProperty<Guid>(DevicePropertyKey.Device_ClassGuid) ==
                    Constants.ScpToolkitLibusbKDeviceClassGuid), ids);
    }
}
