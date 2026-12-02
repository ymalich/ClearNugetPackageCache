using System;
using System.IO;

namespace ClearNugetPackageCache.Tests;

/// <summary>
/// Isolated directory for a single test. It is located under the test output
/// folder so that the tests never touch the real NuGet cache.
/// </summary>
public sealed class TestDirectory : IDisposable
{
    public static readonly DateTime Old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Local);

    public string Root { get; }

    public TestDirectory()
    {
        Root = Path.Combine(AppContext.BaseDirectory, "test-temp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string CreateVersion(string packageName, string version, int fileSize = 2000, DateTime? created = null)
    {
        var directory = Path.Combine(Root, packageName, version);
        Directory.CreateDirectory(directory);
        WriteFile(Path.Combine(directory, "content.bin"), fileSize);
        SetCreationTime(directory, created ?? Old);
        return directory;
    }

    public string CreateVersionFolder(string packageName, string version, DateTime created)
    {
        var directory = Path.Combine(Root, packageName, version);
        Directory.CreateDirectory(directory);
        SetCreationTime(directory, created);
        return directory;
    }

    public static void WriteFile(string filePath, int length, int seed = 1)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var data = new byte[length];
        new Random(seed).NextBytes(data);
        File.WriteAllBytes(filePath, data);
    }

    public static void SetCreationTime(string path, DateTime time)
    {
        Directory.SetCreationTime(path, time);
        Directory.SetLastWriteTime(path, time);
    }

    public static void SetFileTime(string filePath, DateTime time)
    {
        File.SetCreationTime(filePath, time);
        File.SetLastWriteTime(filePath, time);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch
        {
            // Best effort: a failed cleanup must not fail the test run.
        }
    }
}
