using System;
using Xunit;

namespace ClearNugetPackageCache.Tests;

public class PackageVersionTests
{
    [Theory]
    [InlineData("1.0.0", "2.0.0", -1)]
    [InlineData("2.0.0", "10.0.0", -1)]
    [InlineData("1.5.0", "2.0.0", -1)]
    [InlineData("1.0.0.1", "1.0.0.2", -1)]
    [InlineData("1.0.0", "1.0.0", 0)]
    [InlineData("1.0", "1.0.0", 0)]
    [InlineData("1.0.0+abc", "1.0.0+xyz", 0)]
    [InlineData("1.0.0-beta.2", "1.0.0-beta.10", -1)]
    [InlineData("1.0.0-beta.10", "1.0.0", -1)]
    [InlineData("1.0.0-alpha", "1.0.0-beta", -1)]
    [InlineData("1.0.0-alpha.1", "1.0.0-alpha", 1)]
    [InlineData("1.0.0-Beta", "1.0.0-beta", 0)]
    [InlineData("1.0.0-99999999999999999999", "1.0.0-100000000000000000000", -1)]
    public void CompareTo_follows_semver(string left, string right, int expected)
    {
        Assert.True(Program.PackageVersion.TryParse(left, out var leftVersion));
        Assert.True(Program.PackageVersion.TryParse(right, out var rightVersion));

        Assert.Equal(expected, Math.Sign(leftVersion!.CompareTo(rightVersion)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.0.0.0.0")]
    [InlineData("1..0")]
    [InlineData("1.0.0-")]
    [InlineData("1.0.0-beta..1")]
    [InlineData("-1.0.0")]
    public void TryParse_rejects_invalid_values(string value)
    {
        Assert.False(Program.PackageVersion.TryParse(value, out _));
    }
}
