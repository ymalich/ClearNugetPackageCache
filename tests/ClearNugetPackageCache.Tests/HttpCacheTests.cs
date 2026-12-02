using System;
using System.IO;
using Xunit;

namespace ClearNugetPackageCache.Tests;

public class HttpCacheTests : TestBase
{
    [Fact]
    public void Deletes_entry_when_all_files_are_old()
    {
        SetEnvironment("NUGET_HTTP_CACHE_PATH", Dir.Root);
        var folder = Path.Combine(Dir.Root, "source");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "data.bin");
        TestDirectory.WriteFile(file, 2000);
        TestDirectory.SetCreationTime(folder, TestDirectory.Old);
        TestDirectory.SetFileTime(file, TestDirectory.Old);

        var size = Program.CleanUpNugetPackageCache(DateTime.Today);

        Assert.False(Directory.Exists(folder));
        Assert.True(size > 0);
        Assert.False(Program._hadErrors);
    }

    [Fact]
    public void Keeps_old_folder_with_fresh_file()
    {
        SetEnvironment("NUGET_HTTP_CACHE_PATH", Dir.Root);
        var folder = Path.Combine(Dir.Root, "source");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "data.bin");
        TestDirectory.WriteFile(file, 2000);
        TestDirectory.SetCreationTime(folder, TestDirectory.Old);

        var size = Program.CleanUpNugetPackageCache(DateTime.Today.AddDays(-1));

        Assert.True(Directory.Exists(folder));
        Assert.Equal(0, size);
    }

    [Fact]
    public void Deletes_new_folder_with_old_files()
    {
        SetEnvironment("NUGET_HTTP_CACHE_PATH", Dir.Root);
        var folder = Path.Combine(Dir.Root, "source");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "data.bin");
        TestDirectory.WriteFile(file, 2000);
        TestDirectory.SetFileTime(file, TestDirectory.Old);

        Program.CleanUpNugetPackageCache(DateTime.Today);

        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void Reports_newest_file_timestamp()
    {
        var folder = Path.Combine(Dir.Root, "source");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "data.bin");
        TestDirectory.WriteFile(file, 2000);
        TestDirectory.SetFileTime(file, new DateTime(2021, 6, 1));

        Program.GetDirectoryStats(folder, out var newestTimestamp);

        Assert.Equal(new DateTime(2021, 6, 1), newestTimestamp);
    }
}
