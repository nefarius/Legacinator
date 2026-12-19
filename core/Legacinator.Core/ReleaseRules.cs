using System;

namespace Legacinator.Core;

public static class ReleaseRules
{
    public static bool IsNewer(string tag, Version current)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        string value = tag.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? tag.Substring(1) : tag;
        return Version.TryParse(value, out Version latest) && latest > current;
    }
}
