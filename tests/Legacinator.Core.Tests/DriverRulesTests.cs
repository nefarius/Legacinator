using System;

using Legacinator.Core;

using Xunit;

namespace Legacinator.Core.Tests;

public class DriverRulesTests
{
    [Theory]
    [InlineData("1.21.441.0", "1.21.442.0", true)]
    [InlineData("1.21.442.0", "1.21.442.0", false)]
    [InlineData("1.21.442.1", "1.21.442.0", false)]
    [InlineData("1.2.97.0", "1.2.98.0", true)]
    [InlineData("1.2.98.0", "1.2.98.0", false)]
    [InlineData("1.21", "1.21.442.0", true)]
    public void IsOlderThan_uses_version_ordering(string version, string threshold, bool older)
    {
        Assert.Equal(older, DriverVersionRules.IsOlderThan(new Version(version), new Version(threshold)));
    }

    [Theory]
    [InlineData("1.0", true)]
    [InlineData("1.9.9.9", true)]
    [InlineData("0.0.0.0", false)]
    [InlineData("2.0", false)]
    [InlineData("2.0.0.0", false)]
    [InlineData("3.0.0.0", false)]
    [InlineData(null, false)]
    public void Only_major_version_one_is_legacy(string? version, bool legacy)
    {
        Version.TryParse(version, out Version? parsed);
        Assert.Equal(legacy, DriverVersionRules.IsVersionOne(parsed));
    }

    [Theory]
    [InlineData("oem123.inf", true)]
    [InlineData("OEM0.INF", true)]
    [InlineData("DS3controller.INF", true)]
    [InlineData("ds4controller.inf", false)]
    [InlineData("prefix-ds3controller.inf.bak", false)]
    [InlineData(@"..\oem12.inf", false)]
    [InlineData("oem.inf", false)]
    [InlineData("oem１２.inf", false)]
    [InlineData("oem9.inf\n", false)]
    [InlineData("oem9.inf.bak", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_bound_package_names_are_accepted(string? name, bool allowed)
    {
        Assert.Equal(allowed, DriverPackageRules.MatchesBoundName(name, "ds3controller.inf"));
    }

    [Theory]
    [InlineData("gen1", "1.21.441.0", true)]
    [InlineData("gen1", "1.21.442.0", false)]
    [InlineData("gen1", "1.22.0.0", false)]
    [InlineData("gen1", "0.0.0.0", false)]
    [InlineData("gen1", "1.21", false)]
    [InlineData("gen1", null, false)]
    [InlineData("HP", "1.14.0.0", false)]
    [InlineData(null, "1.14.0.0", false)]
    public void Gen1_requires_an_exact_id_and_known_outdated_version(string? id, string? version, bool eligible)
    {
        Version.TryParse(version, out Version? parsed);
        Assert.Equal(eligible, DriverVersionRules.IsOutdatedGen1(id, "Gen1", parsed, new Version("1.21.442.0")));
    }
}
