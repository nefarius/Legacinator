using System;
using System.Collections.Generic;

namespace Legacinator.Core;

/// <summary>Identifies legacy packages independently of the devices using newer versions.</summary>
public sealed class OrphanPackageRules
{
    public static readonly Version ViGEmBusLatest = new("1.21.442.0");
    public static readonly Version HidHideLatest = new("1.2.98.0");
    public static readonly Guid NullPdoClass = new("409ED5DE-6FC0-4566-BDB6-4878D965D914");
    public static readonly Guid DsHidMiniClass = new("2B959C9D-A4ED-4464-809D-0F1118CF055D");

    private static readonly Guid SystemClass = new("4D36E97D-E325-11CE-BFC1-08002BE10318");
    private static readonly Guid BluetoothClass = new("E0CBF06C-CD8B-4647-BB8A-263B43F0F974");

    private static readonly Dictionary<string, OrphanPackageRules> Catalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BthPS3_PDO_NULL_Device.inf"] = new("BthPS3", NullPdoClass, "BthPS3_PDO_NULL_Device.cat"),
        ["BthPS3.inf"] = new("BthPS3", BluetoothClass, "BthPS3.sys", "BthPS3"),
        ["BthPS3PSM.inf"] = new("BthPS3", SystemClass, "BthPS3PSM.sys", "BthPS3PSM"),
        ["dshidmini.inf"] = new("DsHidMini", DsHidMiniClass, "dshidmini.dll"),
        ["ViGEmBus.inf"] = new("ViGEmBus", SystemClass, "ViGEmBus.sys", "ViGEmBus", ViGEmBusLatest),
        ["HidHide.inf"] = new("HidHide", SystemClass, "HidHide.sys", "HidHide", HidHideLatest)
    };

    private readonly Guid _classGuid;
    private readonly Version _threshold;

    private OrphanPackageRules(string product, Guid classGuid, string associatedFile, string service = null,
        Version threshold = null)
    {
        Product = product;
        _classGuid = classGuid;
        AssociatedFile = associatedFile;
        Service = service;
        _threshold = threshold;
    }

    public string Product { get; }
    public string AssociatedFile { get; }
    public string Service { get; }

    // Published OEM numbers are reusable. Compare the repository identity as well.
    public static bool SamePackage(string reviewedPath, Version reviewedVersion, string path, Version version)
    {
        return !string.IsNullOrWhiteSpace(reviewedPath) && reviewedVersion != null &&
            string.Equals(reviewedPath, path, StringComparison.OrdinalIgnoreCase) && reviewedVersion == version;
    }

    public static OrphanPackageRules Match(string publishedName, string originalName, string provider,
        Guid classGuid, Version version, bool inbox, int? boundDevices)
    {
        if (inbox || boundDevices != 0 || !DriverPackageRules.IsPublishedName(publishedName) ||
            !string.Equals(provider, "Nefarius Software Solutions e.U.", StringComparison.OrdinalIgnoreCase) ||
            originalName == null || !Catalog.TryGetValue(originalName, out var rule) || classGuid != rule._classGuid ||
            version == null || version.Major < 1 || version.Revision < 0)
        {
            return null;
        }

        bool legacy = rule._threshold == null
            ? DriverVersionRules.IsVersionOne(version)
            : DriverVersionRules.IsOlderThan(version, rule._threshold);
        return legacy ? rule : null;
    }
}
