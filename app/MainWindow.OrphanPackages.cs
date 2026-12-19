using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using Legacinator.Core;

using Microsoft.Win32;

using Nefarius.Utilities.DeviceManagement.Drivers;
using Nefarius.Utilities.DeviceManagement.PnP;

using Serilog;

namespace Legacinator;

public partial class MainWindow
{
    private void DetectOrphanPackages()
    {
        try
        {
            foreach (DriverStorePackage package in DriverStore.GetPackages(includeInbox: false))
            {
                OrphanPackageRules rule;
                try
                {
                    rule = GetOrphanRule(package);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Unable to verify driver package {Inf}", package.PublishedName);
                    AddInspectionWarning("Driver store");
                    continue;
                }

                if (rule == null) continue;

                string name = package.PublishedName;
                string title = $"Unused driver package · {name} · v{package.DriverVersion}";
                string[] details = { package.OriginalInfName, package.Provider, package.StoreInfPath };
                string confirmation = $"Remove {package.OriginalInfName} ({name}) from the driver store? " +
                    "No installed or disconnected device is using it. You may need the installer to use this version again.";

                _rows.Add(new ScanRow(rule.Product, title, FindingKind.Maintenance, "Remove package",
                    () => Task.Run(() => RemoveOrphanPackage(package)), details, confirmation));
                Log.Information("Found unused legacy package {Inf} ({Original}, v{Version})",
                    name, package.OriginalInfName, package.DriverVersion);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unable to inspect unused driver packages");
            AddInspectionWarning("Driver store");
        }
    }

    private static OrphanPackageRules GetOrphanRule(DriverStorePackage package)
    {
        // The driver-store snapshot includes bindings to non-present devices.
        var rule = OrphanPackageRules.Match(package.PublishedName, package.OriginalInfName, package.Provider,
            package.ClassGuid, package.DriverVersion, package.IsInbox, package.BoundDeviceInstanceIds?.Count);
        if (rule == null || !Path.IsPathRooted(package.StoreInfPath) ||
            !string.Equals(Path.GetFileName(package.StoreInfPath), package.OriginalInfName,
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // A class filter can be in use without a device bound to its INF.
        if (rule.Service != null)
        {
            using RegistryKey service = Registry.LocalMachine.OpenSubKey(
                $@"SYSTEM\CurrentControlSet\Services\{rule.Service}");
            if (service != null) return null;
            if (rule.Service == Constants.BthPS3FilterServiceName &&
                DeviceClassFilters.GetLower(DeviceClassIds.Bluetooth)?.Contains(rule.Service,
                    StringComparer.OrdinalIgnoreCase) == true) return null;
            if (rule.Service == "HidHide" &&
                DeviceClassFilters.GetUpper(DeviceClassIds.HumanInterfaceDevices)?.Contains(rule.Service,
                    StringComparer.OrdinalIgnoreCase) == true) return null;
        }

        string contents = InfAssociation.Decode(File.ReadAllBytes(Path.Combine(InfDir, package.PublishedName)));
        if (rule.Product == "ViGEmBus" &&
            contents.IndexOf(Constants.ViGEmBusHPForkHardwareId, StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return null;
        }

        return InfAssociation.AssociatesDriverFile(contents, rule.AssociatedFile) ? rule : null;
    }

    private static void RemoveOrphanPackage(DriverStorePackage reviewed)
    {
        string name = reviewed.PublishedName;
        // An OEM number can be reused between the scan and confirmation.
        var current = DriverStore.GetPackages(includeInbox: false)
            .SingleOrDefault(p => string.Equals(p.PublishedName, name, StringComparison.OrdinalIgnoreCase));
        if (current == null || !OrphanPackageRules.SamePackage(reviewed.StoreInfPath, reviewed.DriverVersion,
                current.StoreInfPath, current.DriverVersion) || GetOrphanRule(current) == null)
        {
            throw new InvalidOperationException("The package changed or is now in use. Review the refreshed results.");
        }

        Log.Information("Removing unused package {Inf} from {Path}", name, current.StoreInfPath);
        // No force flag. Windows checks for newly bound devices at uninstall time.
        if (!SetupUninstallOEMInfW(name, 0, IntPtr.Zero))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        if (File.Exists(Path.Combine(InfDir, name)) || DriverStore.GetPackages(includeInbox: false).Any(p =>
                string.Equals(p.StoreInfPath, reviewed.StoreInfPath, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Windows still lists this package in the driver store.");
        }
        Log.Information("Verified removal of unused package {Inf}", name);
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool SetupUninstallOEMInfW(string infFileName, uint flags, IntPtr reserved);
}
