using System;
using System.Text.RegularExpressions;

namespace Legacinator.Core;

public static class DriverVersionRules
{
    public static bool IsOlderThan(Version version, Version threshold)
    {
        return version < threshold;
    }

    public static bool IsVersionOne(Version version)
    {
        return version?.Major == 1;
    }

    public static bool IsOutdatedGen1(string primaryId, string expectedId, Version version, Version threshold)
    {
        return string.Equals(primaryId, expectedId, StringComparison.OrdinalIgnoreCase)
            && version != null && version.Build >= 0 && version.Revision >= 0
            && version > new Version(0, 0, 0, 0) && version < threshold;
    }
}

public static class DriverPackageRules
{
    // Only accept a published OEM basename or the specific original INF for this device.
    public static bool MatchesBoundName(string name, string originalName)
    {
        return !string.IsNullOrEmpty(name) &&
            (name.Equals(originalName, StringComparison.OrdinalIgnoreCase) || IsPublishedName(name));
    }

    public static bool IsPublishedName(string name)
    {
        return name != null &&
            Regex.IsMatch(name, @"\Aoem[0-9]+\.inf\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
