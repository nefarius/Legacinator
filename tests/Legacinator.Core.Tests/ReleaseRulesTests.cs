using System;

using Legacinator.Core;

using Xunit;

namespace Legacinator.Core.Tests;

public class ReleaseRulesTests
{
    [Theory]
    [InlineData("v1.12.4", true)]
    [InlineData("V1.13.0", true)]
    [InlineData("10.0.0", true)]
    [InlineData("v1.12.3", false)]
    [InlineData("1.12.3.0", false)]
    [InlineData("v1.12.2", false)]
    [InlineData("x2.0.0", false)]
    [InlineData("v2.0.0-rc1", false)]
    [InlineData("v", false)]
    [InlineData(null, false)]
    public void Compares_numeric_release_tags(string? tag, bool expected)
    {
        Assert.Equal(expected, ReleaseRules.IsNewer(tag, new Version("1.12.3.0")));
    }
}
