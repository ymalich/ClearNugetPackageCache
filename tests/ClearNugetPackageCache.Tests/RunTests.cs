using System;
using System.IO;
using Xunit;

namespace ClearNugetPackageCache.Tests;

public class RunTests : TestBase
{
    [Theory]
    [InlineData("--maxDays:abc")]
    [InlineData("--maxDays:-1")]
    [InlineData("+maxMonths:12")]
    [InlineData("--maxDays:5", "--maxMonths:2")]
    public void Invalid_arguments_return_error_code(params string[] args)
    {
        SetEmptyCaches();

        Assert.Equal(1, Program.Run(args));
    }

    [Fact]
    public void Help_returns_success()
    {
        SetEmptyCaches();

        Assert.Equal(0, Program.Run(new[] { "-h" }));
        Assert.Contains("Options:", Output.ToString());
    }

    [Fact]
    public void DontKeepLatestVersion_deletes_old_versions_too()
    {
        SetEmptyCaches();
        var old = Dir.CreateVersion(Path.Combine("global-packages", "pkg"), "1.0.0");
        var latest = Dir.CreateVersion(Path.Combine("global-packages", "pkg"), "2.0.0");

        var exitCode = Program.Run(new[] { "--maxDays:30", "--dontKeepLatestVersion" });

        Assert.Equal(0, exitCode);
        Assert.False(Directory.Exists(old));
        Assert.False(Directory.Exists(latest));
    }

    [Fact]
    public void KeepOneLatestOnly_deletes_only_the_highest_version()
    {
        SetEmptyCaches();
        var old = Dir.CreateVersion(Path.Combine("global-packages", "pkg"), "1.0.0", created: DateTime.Now);
        var latest = Dir.CreateVersion(Path.Combine("global-packages", "pkg"), "2.0.0", created: DateTime.Now);

        var exitCode = Program.Run(new[] { "--keepOneLatestOnly" });

        Assert.Equal(0, exitCode);
        Assert.False(Directory.Exists(old));
        Assert.True(Directory.Exists(latest));
    }

    [Fact]
    public void Failed_deletion_returns_error_code()
    {
        SetEmptyCaches();
        var version = Dir.CreateVersion(Path.Combine("global-packages", "pkg"), "1.0.0");
        var lockedFile = Path.Combine(version, "content.bin");

        int exitCode;
        using (new FileStream(lockedFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            exitCode = Program.Run(new[] { "--maxDays:30", "--dontKeepLatestVersion" });
        }

        Assert.Equal(1, exitCode);
        Assert.True(Directory.Exists(version));
    }

    [Fact]
    public void KeepOneLatestOnly_warns_about_maxDays()
    {
        SetEmptyCaches();

        Program.Run(new[] { "--keepOneLatestOnly", "--maxDays:30" });

        Assert.Contains("Warning:", Output.ToString());
    }
}
