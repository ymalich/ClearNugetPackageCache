using System.IO;
using Xunit;

namespace ClearNugetPackageCache.Tests;

public class DiskSizeTests : TestBase
{
    [Fact]
    public void Empty_file_uses_no_space()
    {
        var file = Path.Combine(Dir.Root, "empty.bin");
        File.WriteAllBytes(file, new byte[0]);

        Assert.Equal(0, Program.GetSizeOnDisk(file));
    }

    [Fact]
    public void Non_empty_file_uses_whole_clusters()
    {
        var file = Path.Combine(Dir.Root, "data.bin");
        TestDirectory.WriteFile(file, 5000, seed: 7);

        var clusterSize = Program.GetClusterSize(file);
        var sizeOnDisk = Program.GetSizeOnDisk(file);

        Assert.True(sizeOnDisk >= 5000);
        Assert.Equal(0, sizeOnDisk % clusterSize);
    }

    [Fact]
    public void Directory_size_sums_file_sizes()
    {
        var first = Path.Combine(Dir.Root, "first.bin");
        var second = Path.Combine(Dir.Root, "second.bin");
        TestDirectory.WriteFile(first, 3000, seed: 1);
        TestDirectory.WriteFile(second, 5000, seed: 2);

        var expected = Program.GetSizeOnDisk(first) + Program.GetSizeOnDisk(second);

        Assert.Equal(expected, Program.GetDirectorySize(Dir.Root));
    }
}
