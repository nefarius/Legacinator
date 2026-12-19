using System.Linq;

using Legacinator.Core;

using Xunit;

namespace Legacinator.Core.Tests;

public class ScanResultsTests
{
    private readonly Finding _apps = new("HidHide", "Applications", FindingKind.Maintenance,
        new[] { "a.exe", "b.exe" });

    [Fact]
    public void Populated_lists_are_grouped_without_reporting_problems()
    {
        Finding[] rows = { _apps, new("HidHide", "Devices", FindingKind.Maintenance) };
        Assert.Empty(Finding.Group(rows, false));
        Assert.Equal(rows, Assert.Single(Finding.Group(rows, true)).ToArray());
    }

    [Fact]
    public void Issues_are_grouped_by_product_with_critical_entries_first()
    {
        Finding warning = new("HidHide", "Driver", FindingKind.Warning);
        Finding critical = new("HidHide", "Updater", FindingKind.Critical);
        Finding[] rows = { _apps, new("BthPS3", "Driver", FindingKind.Warning), warning, critical };
        var groups = Finding.Group(rows, false).ToArray();
        Assert.Equal(2, groups.Length);
        Assert.Equal(new[] { critical, warning }, groups[0].ToArray());
        Assert.Equal("BthPS3", groups[1].Key);
    }

    [Fact]
    public void Selection_is_scoped_to_the_reviewed_list()
    {
        string[] current = { "b.exe", "A.exe" };
        Assert.True(_apps.CanRemove(current, new[] { "a.exe" }));
        Assert.True(_apps.CanRemove(current, _apps.Values));
        Assert.False(_apps.CanRemove(current, new[] { "other.exe" }));
        Assert.False(_apps.CanRemove(current, System.Array.Empty<string>()));
    }

    [Theory]
    [InlineData("a.exe")]
    [InlineData("a.exe,b.exe,c.exe")]
    [InlineData("a.exe,c.exe")]
    [InlineData("a.exe,b.exe,B.EXE")]
    public void Changes_outside_the_app_require_another_review(string values)
    {
        Assert.False(_apps.CanRemove(values.Split(','), new[] { "a.exe" }));
    }

    [Fact]
    public void Reordered_duplicates_must_retain_their_counts()
    {
        Finding list = new("HidHide", "Devices", FindingKind.Maintenance, new[] { "A", "A", "B" });
        string[] selected = { "B" };
        Assert.True(list.CanRemove(new[] { "b", "A", "a" }, selected));
        Assert.False(list.CanRemove(new[] { "A", "B" }, selected));
        Assert.False(list.CanRemove(new[] { "A", "B", "B" }, selected));
    }
}
