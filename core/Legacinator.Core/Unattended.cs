using System;
using System.Collections.Generic;
using System.Linq;

namespace Legacinator.Core;

public enum LaunchMode { Interactive, Scan, RepairUpdaters, Invalid }
public enum ScanExitCode { Clean = 0, Issues = 1, InvalidArguments = 2, Failed = 3 }

public static class Unattended
{
    public static LaunchMode Parse(string[] args)
    {
        if (args.Length == 0) return LaunchMode.Interactive;
        var switches = new HashSet<string>(args, StringComparer.OrdinalIgnoreCase);
        if (switches.Count != args.Length || !switches.Contains("--silent")) return LaunchMode.Invalid;
        if (args.Length == 1) return LaunchMode.Scan;
        return args.Length == 2 && switches.Contains("--repair-updaters")
            ? LaunchMode.RepairUpdaters : LaunchMode.Invalid;
    }

    public static ScanExitCode Run(LaunchMode mode, Func<ScanSnapshot> scan)
    {
        if (mode is not (LaunchMode.Scan or LaunchMode.RepairUpdaters)) return ScanExitCode.InvalidArguments;

        ScanSnapshot result = scan();
        if (result.Incomplete) return ScanExitCode.Failed;
        if (mode == LaunchMode.RepairUpdaters && result.UpdaterRepairs.Count > 0)
        {
            foreach (Action repair in result.UpdaterRepairs) repair();
            result = scan();
            if (result.Incomplete || result.UpdaterRepairs.Count > 0) return ScanExitCode.Failed;
        }

        return result.Issues > 0 ? ScanExitCode.Issues : ScanExitCode.Clean;
    }
}

public sealed class ScanSnapshot
{
    public ScanSnapshot(IEnumerable<Finding> findings, bool incomplete, IEnumerable<Action> updaterRepairs)
    {
        Issues = findings.Count(row => row.Kind != FindingKind.Maintenance);
        Incomplete = incomplete;
        UpdaterRepairs = updaterRepairs.ToArray();
    }

    public int Issues { get; }
    public bool Incomplete { get; }
    public IReadOnlyList<Action> UpdaterRepairs { get; }
}
