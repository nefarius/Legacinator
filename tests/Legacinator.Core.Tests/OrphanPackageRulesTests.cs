using System;

using Legacinator.Core;

using Xunit;

namespace Legacinator.Core.Tests;

public class OrphanPackageRulesTests
{
    private const string Provider = "Nefarius Software Solutions e.U.";
    private const string NullPdo = "BthPS3_PDO_NULL_Device.inf";
    private const string PdoClass = "409ED5DE-6FC0-4566-BDB6-4878D965D914";
    private const string SystemClass = "4D36E97D-E325-11CE-BFC1-08002BE10318";
    private static readonly Version Legacy = new("1.1.4.0");

    [Theory]
    [InlineData(NullPdo, PdoClass, "1.1.4.0", "BthPS3")]
    [InlineData(NullPdo, PdoClass, "3.2.1.2117", null)]
    [InlineData("bthps3.inf", "E0CBF06C-CD8B-4647-BB8A-263B43F0F974", "1.1.4.0", "BthPS3")]
    [InlineData("bthps3psm.inf", SystemClass, "1.1.4.0", "BthPS3")]
    [InlineData("bthps3psm.inf", SystemClass, "3.2.1.2117", null)]
    [InlineData("dshidmini.inf", "2B959C9D-A4ED-4464-809D-0F1118CF055D", "1.2.3.4", "DsHidMini")]
    [InlineData("dshidmini.inf", "2B959C9D-A4ED-4464-809D-0F1118CF055D", "2.0.0.0", null)]
    [InlineData("vigembus.inf", SystemClass, "1.16.112.0", "ViGEmBus")]
    [InlineData("vigembus.inf", SystemClass, "1.21.442.0", null)]
    [InlineData("HidHide.inf", SystemClass, "1.2.97.0", "HidHide")]
    [InlineData("HidHide.inf", SystemClass, "1.2.98.0", null)]
    [InlineData("HidHide.inf", SystemClass, "1.7.336.0", null)]
    [InlineData(NullPdo, SystemClass, "1.1.4.0", null)]
    [InlineData(NullPdo, PdoClass, "1.1", null)]
    [InlineData(NullPdo, PdoClass, "0.0.0.0", null)]
    [InlineData("unknown.inf", PdoClass, "1.1.4.0", null)]
    public void Only_known_legacy_packages_match(string original, string deviceClass, string version, string? expected)
    {
        var rule = OrphanPackageRules.Match("OEM64.INF", original, Provider, new Guid(deviceClass),
            new Version(version), false, 0);
        Assert.Equal(expected, rule?.Product);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 3)]
    [InlineData(false, null)]
    public void Inbox_bound_or_unknown_binding_state_prevents_removal(bool inbox, int? bindings)
    {
        Assert.Null(OrphanPackageRules.Match("oem64.inf", NullPdo, Provider, new Guid(PdoClass), Legacy,
            inbox, bindings));
    }

    [Theory]
    [InlineData("oem64.inf", "Other provider")]
    [InlineData("oem64.inf", null)]
    [InlineData("oem64.inf.bak", Provider)]
    [InlineData("folder/oem64.inf", Provider)]
    [InlineData(NullPdo, Provider)]
    [InlineData(null, Provider)]
    public void Requires_published_basename_and_known_provider(string? name, string? provider)
    {
        Assert.Null(OrphanPackageRules.Match(name, NullPdo, provider, new Guid(PdoClass), Legacy, false, 0));
    }

    [Fact]
    public void Reused_number_cannot_authorize_a_different_package()
    {
        Assert.True(OrphanPackageRules.SamePackage("store/a", Legacy, "STORE/A", Legacy));
        Assert.False(OrphanPackageRules.SamePackage("store/a", Legacy, "store/b", Legacy));
        Assert.False(OrphanPackageRules.SamePackage("store/a", Legacy, "store/a", new Version("1.1.5.0")));
    }
}
