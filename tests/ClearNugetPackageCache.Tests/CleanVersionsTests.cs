using System;
using System.IO;
using Xunit;

namespace ClearNugetPackageCache.Tests;

public class CleanVersionsTests : TestBase
{
    [Fact]
    public void Keeps_latest_version_when_older_one_is_old()
    {
        var package = Path.Combine(Dir.Root, "pkg");
        var old = Dir.CreateVersion("pkg", "1.0.0");
        var latest = Dir.CreateVersion("pkg", "2.0.0");

        long size = 0;
        Program.CleanVersionsInPackageFolder(package, DateTime.Today, keepAtLeastOneLatestVersion: true, ref size);

        Assert.False(Directory.Exists(old));
        Assert.True(Directory.Exists(latest));
        Assert.True(size > 0);
        Assert.False(Program._hadErrors);
    }

    [Fact]
    public void Deletes_latest_version_when_keep_latest_is_disabled()
    {
        var package = Path.Combine(Dir.Root, "pkg");
        var v1 = Dir.CreateVersion("pkg", "1.0.0");
        var v2 = Dir.CreateVersion("pkg", "2.0.0");

        long size = 0;
        Program.CleanVersionsInPackageFolder(package, DateTime.Today, keepAtLeastOneLatestVersion: false, ref size);

        Assert.False(Directory.Exists(v1));
        Assert.False(Directory.Exists(v2));
        Assert.True(size > 0);
        Assert.False(Program._hadErrors);
    }

    [Fact]
    public void Recent_version_is_not_deleted()
    {
        var package = Path.Combine(Dir.Root, "pkg");
        var recent = Dir.CreateVersion("pkg", "1.0.0", created: DateTime.Now);

        long size = 0;
        Program.CleanVersionsInPackageFolder(package, DateTime.Today.AddDays(-1), keepAtLeastOneLatestVersion: true, ref size);

        Assert.True(Directory.Exists(recent));
        Assert.Equal(0, size);
    }

    [Fact]
    public void Locked_file_prevents_deletion_and_sets_error_flag()
    {
        var package = Path.Combine(Dir.Root, "pkg");
        var version = Dir.CreateVersion("pkg", "1.0.0");
        var lockedFile = Path.Combine(version, "content.bin");

        long size = 0;
        using (new FileStream(lockedFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Program.CleanVersionsInPackageFolder(package, DateTime.Today, keepAtLeastOneLatestVersion: false, ref size);
        }

        Assert.True(Directory.Exists(version));
        Assert.Equal(0, size);
        Assert.True(Program._hadErrors);
    }

    [Fact]
    public void Latest_version_survives_when_older_version_cannot_be_deleted()
    {
        var package = Path.Combine(Dir.Root, "pkg");
        var old = Dir.CreateVersion("pkg", "1.0.0");
        var latest = Dir.CreateVersion("pkg", "2.0.0");
        var lockedFile = Path.Combine(old, "content.bin");

        long size = 0;
        using (new FileStream(lockedFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Program.CleanVersionsInPackageFolder(package, DateTime.Today, keepAtLeastOneLatestVersion: true, ref size);
        }

        Assert.True(Directory.Exists(old));
        Assert.True(Directory.Exists(latest));
        Assert.True(Program._hadErrors);
    }
}
