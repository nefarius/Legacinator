using System;

using Xunit;

namespace Legacinator.Core.Tests;

public class UnattendedTests
{
    [Theory]
    [InlineData("", LaunchMode.Interactive)]
    [InlineData("--silent", LaunchMode.Scan)]
    [InlineData("--silent --repair-updaters", LaunchMode.RepairUpdaters)]
    [InlineData("--REPAIR-UPDATERS --Silent", LaunchMode.RepairUpdaters)]
    [InlineData("--repair-updaters", LaunchMode.Invalid)]
    [InlineData("--silent --silent", LaunchMode.Invalid)]
    [InlineData("--silent --remove", LaunchMode.Invalid)]
    [InlineData("--silent --repair-updaters --remove", LaunchMode.Invalid)]
    public void ParseRequiresExplicitSilentMode(string input, LaunchMode expected)
    {
        Assert.Equal(expected, Unattended.Parse(input.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
    }

    [Fact]
    public void InvalidArgumentsNeverScan()
    {
        Assert.Equal(ScanExitCode.InvalidArguments,
            Unattended.Run(LaunchMode.Invalid, () => throw new InvalidOperationException()));
    }

    [Theory]
    [InlineData(FindingKind.Maintenance, ScanExitCode.Clean)]
    [InlineData(FindingKind.Warning, ScanExitCode.Issues)]
    [InlineData(FindingKind.Critical, ScanExitCode.Issues)]
    public void ScanReportsIssuesWithoutRunningRepairs(FindingKind kind, ScanExitCode expected)
    {
        var row = new Finding("Product", "Title", kind);
        var scan = new ScanSnapshot(new[] { row }, false, new Action[] { () => throw new InvalidOperationException() });
        Assert.Equal(expected, Unattended.Run(LaunchMode.Scan, () => scan));
    }

    [Theory]
    [InlineData(LaunchMode.Scan)]
    [InlineData(LaunchMode.RepairUpdaters)]
    public void IncompleteScanTakesPrecedenceOverIssuesAndBlocksRepairs(LaunchMode mode)
    {
        var unreadable = new Finding("HidHide", "Application list could not be read", FindingKind.Critical);
        var scan = new ScanSnapshot(new[] { unreadable }, true, new Action[] { () => throw new InvalidOperationException() });
        Assert.Equal(ScanExitCode.Failed, Unattended.Run(mode, () => scan));
    }

    [Theory]
    [InlineData(false, false, false, ScanExitCode.Clean)]
    [InlineData(false, false, true, ScanExitCode.Issues)]
    [InlineData(true, false, false, ScanExitCode.Failed)]
    [InlineData(false, true, false, ScanExitCode.Failed)]
    public void RepairsOnceAndReportsRescan(bool incomplete, bool stillBroken, bool driverIssue, ScanExitCode expected)
    {
        int scans = 0, repairs = 0;
        Action[] fixes = { () => repairs++, () => repairs++ };
        Finding[] rows = { new("Product", "Driver", FindingKind.Warning) };
        ScanSnapshot Scan() => ++scans == 1
            ? new ScanSnapshot(rows, false, fixes)
            : new ScanSnapshot(driverIssue ? rows : Array.Empty<Finding>(), incomplete,
                stillBroken ? fixes : Array.Empty<Action>());

        Assert.Equal(expected, Unattended.Run(LaunchMode.RepairUpdaters, Scan));
        Assert.Equal(2, scans);
        Assert.Equal(2, repairs);
    }
}
