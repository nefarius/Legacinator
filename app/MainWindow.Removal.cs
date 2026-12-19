using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Legacinator.Core;

using MahApps.Metro.Controls.Dialogs;

using Nefarius.Utilities.DeviceManagement.PnP;

using Serilog;

namespace Legacinator;

public partial class MainWindow
{
    private async Task RemoveDevicesAsync(Func<IEnumerable<string>> findInstances, string packageName,
        string driverFileName, Func<PnPDevice, bool> eligible, Func<bool> ensureFilterRemoved = null)
    {
        ProgressDialogController controller =
            await this.ShowProgressAsync("Please wait...", "Removing legacy devices and their driver packages");

        bool failed = false;
        bool filterBlocked = false;
        try
        {
            await Task.Run(() =>
            {
                // Snapshot IDs before removal changes the enumeration indices.
                HashSet<string> instances = new(findInstances(), StringComparer.OrdinalIgnoreCase);
                HashSet<string> packages = new(StringComparer.OrdinalIgnoreCase);
                HashSet<string> retained = new(StringComparer.OrdinalIgnoreCase);

                // Keep the driver installed while the class may still reference its service.
                if (ensureFilterRemoved != null && !ensureFilterRemoved())
                {
                    filterBlocked = true;
                    return;
                }

                foreach (string id in instances)
                {
                    try
                    {
                        PnPDevice device = PnPDevice.GetDeviceByInstanceId(id, DeviceLocationFlags.Phantom);
                        if (!eligible(device))
                        {
                            string inf = device.GetProperty<string>(DevicePropertyKey.Device_DriverInfPath);
                            retained.Add(inf);
                            Log.Information("Keeping ineligible device {Instance} and package {Inf}", id, inf);
                            continue;
                        }

                        failed |= !TryRemoveBoundDevice(device, id, driverFileName, packageName, packages, retained);
                    }
                    catch (Exception ex)
                    {
                        failed = true;
                        Log.Error(ex, "Failed to clean up {Instance}", id);
                    }
                }

                // An unreadable instance may share a package with a removed device.
                if (!failed)
                {
                    failed = !DeleteBoundDriverPackages(packages, retained);
                }
            });
        }
        catch (Exception ex)
        {
            failed = true;
            Log.Error(ex, "Failed to clean up {Package}", packageName);
        }
        finally
        {
            await controller.CloseAsync();
        }

        if (filterBlocked)
        {
            await this.ShowMessageAsync("Cleanup blocked",
                "Legacinator could not confirm removal of the HidGuardian class filter. " +
                "The devices and driver packages were left in place. Check Legacinator.log for details.");
        }
        else if (failed)
        {
            await this.ShowMessageAsync("Cleanup incomplete", "Check Legacinator.log for details before retrying.");
        }
        else if (ensureFilterRemoved != null)
        {
            await this.ShowMessageAsync("Reboot recommended", "Restart Windows to finish removing the class filter.");
        }
    }

    private static bool TryRemoveLegacyDevice(string instanceId, string driverFileName, string packageName,
        ISet<string> infsToDelete, ISet<string> infsWithFailedRemoval)
    {
        PnPDevice device = PnPDevice.GetDeviceByInstanceId(instanceId, DeviceLocationFlags.Phantom);
        return TryRemoveBoundDevice(device, instanceId, driverFileName, packageName, infsToDelete, infsWithFailedRemoval);
    }

    private static bool TryRemoveBoundDevice(PnPDevice device, string instanceId, string driverFileName,
        string packageName, ISet<string> infsToDelete, ISet<string> infsWithFailedRemoval)
    {
        string infName = device.GetProperty<string>(DevicePropertyKey.Device_DriverInfPath);
        Guid classGuid = device.GetProperty<Guid>(DevicePropertyKey.Device_ClassGuid);

        if (classGuid == Guid.Empty)
        {
            Log.Warning("Skipping {Instance} because its device class is unavailable", instanceId);
            return false;
        }

        if (!DriverPackageRules.MatchesBoundName(infName, packageName))
        {
            Log.Warning("Skipping {Instance} with unexpected INF {Inf}", instanceId, infName);
            return false;
        }

        if (driverFileName != null && !LegacyDriver.PublishedInfReferences(infName, driverFileName))
        {
            Log.Warning("Skipping {Instance} because {Inf} does not reference {Driver}", instanceId, infName,
                driverFileName);
            return false;
        }

        Log.Information("Removing {Package} device {Instance}", packageName, instanceId);

        bool removedDevice;

        try
        {
            removedDevice = Devcon.Remove(classGuid, instanceId);
        }
        catch
        {
            infsWithFailedRemoval.Add(infName);
            throw;
        }

        if (!removedDevice)
        {
            Log.Warning("Failed to remove {Package} device {Instance}", packageName, instanceId);
            infsWithFailedRemoval.Add(infName);
            return false;
        }

        Log.Information("Removed {Package} device {Instance} bound to {Inf}", packageName, instanceId, infName);
        infsToDelete.Add(infName);
        return true;
    }

    private static bool DeleteBoundDriverPackages(ISet<string> infsToDelete, ISet<string> infsWithFailedRemoval)
    {
        bool deletedAll = true;

        foreach (string infName in infsToDelete)
        {
            if (infsWithFailedRemoval.Contains(infName))
            {
                Log.Warning("Keeping driver package {Inf} because a device is still bound to it", infName);
                deletedAll = false;
                continue;
            }

            try
            {
                Log.Information("Deleting bound driver package {Inf}", infName);
                Devcon.DeleteDriver(infName, Path.Combine(InfDir, infName), forceDelete: false);
                Log.Information("Completed driver package deletion request for {Inf}", infName);
            }
            catch (Exception ex)
            {
                deletedAll = false;
                Log.Error(ex, "Failed to delete driver package {Inf}", infName);
            }
        }

        return deletedAll;
    }
}
