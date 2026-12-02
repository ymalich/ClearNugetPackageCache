using System.Globalization;
using Xunit;

namespace ClearNugetPackageCache.Tests;

public class FormatSizeTests
{
    [Theory]
    [InlineData(0, "0.0 KB")]
    [InlineData(1023, "1.0 KB")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(5000, "4.9 KB")]
    [InlineData(1024 * 1024, "1.0 MB")]
    [InlineData(1024L * 1024 * 1024, "1.0 GB")]
    public void Formats_adaptively(long bytes, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal(expected, Program.FormatSize(bytes));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
