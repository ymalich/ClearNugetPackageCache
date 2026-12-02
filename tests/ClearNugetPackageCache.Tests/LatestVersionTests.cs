using System;
using System.IO;
using Xunit;

namespace ClearNugetPackageCache.Tests;

public class LatestVersionTests : TestBase
{
    [Fact]
    public void Keeps_highest_semver_even_if_another_folder_is_newer()
    {
        var v1 = Dir.CreateVersionFolder("pkg", "1.0.0", new DateTime(2020, 1, 1));
        var v2 = Dir.CreateVersionFolder("pkg", "2.0.0", new DateTime(2021, 1, 1));
        var v15 = Dir.CreateVersionFolder("pkg", "1.5.0", new DateTime(2022, 1, 1));

        var latest = Program.GetLatestVersionFolder(new[] { v1, v2, v15 });

        Assert.Equal("2.0.0", Path.GetFileName(latest));
    }

    [Fact]
    public void Stable_version_wins_over_prerelease()
    {
        var stable = Dir.CreateVersionFolder("pkg", "1.0.0", new DateTime(2019, 1, 1));
        var beta2 = Dir.CreateVersionFolder("pkg", "1.0.0-beta.2", new DateTime(2021, 1, 1));
        var beta10 = Dir.CreateVersionFolder("pkg", "1.0.0-beta.10", new DateTime(2022, 1, 1));

        var latest = Program.GetLatestVersionFolder(new[] { beta10, beta2, stable });

        Assert.Equal("1.0.0", Path.GetFileName(latest));
    }

    [Fact]
    public void Falls_back_to_newest_folder_when_names_are_not_versions()
    {
        var older = Dir.CreateVersionFolder("pkg", "not-a-version", new DateTime(2020, 1, 1));
        var newer = Dir.CreateVersionFolder("pkg", "also-not-a-version", new DateTime(2022, 1, 1));

        var latest = Program.GetLatestVersionFolder(new[] { older, newer });

        Assert.Equal("also-not-a-version", Path.GetFileName(latest));
    }
}
