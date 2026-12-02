using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

internal class Program
{
    // garbage collection optimization - reuse the same buffer
    private static long[] _bufferRetrievalPointers = new long[1000];

    private static readonly Dictionary<string, long> _clusterSizes =
        new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

    internal static bool _hadErrors;

    private static void Main(string[] args)
    {
        try
        {
            Environment.ExitCode = Run(args);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error: " + ex.Message);
            Environment.ExitCode = 1;
        }
    }

    internal static int Run(string[] args)
    {
        const int defaultAgeDays = 30 * 6;

        if (args.Any(x => x is "-h" or "-?" or "/h" or "/?"))
        {
            PrintHelp();
            return 0;
        }

        if (args.Length == 0)
        {
            Console.WriteLine($"Press Enter key to start deleting Nuget package versions older than 180 days (except the latest version of each).");
            Console.WriteLine($"You can run the tool with the -h option to display help about additional options.");
            Console.WriteLine($"Press any key to continue.");
            if (!Console.IsInputRedirected)
            {
                Console.ReadKey();
            }
        }

        var unknownArguments = args.Where(x => !IsKnownArgument(x)).ToArray();
        if (unknownArguments.Length > 0)
        {
            Console.WriteLine($"Error: unknown option(s): {string.Join(", ", unknownArguments)}");
            Console.WriteLine("Run with -h to see available options.");
            return 1;
        }

        var maxDaysArguments = args.Where(x => x.StartsWith("--maxDays:", StringComparison.OrdinalIgnoreCase)).ToArray();
        var maxMonthsArguments = args.Where(x => x.StartsWith("--maxMonths:", StringComparison.OrdinalIgnoreCase)).ToArray();

        if (maxDaysArguments.Length > 0 && maxMonthsArguments.Length > 0)
        {
            Console.WriteLine("Error: --maxDays and --maxMonths cannot be used together.");
            return 1;
        }

        var keepAtLeastOneLatestVersion = true;
        var oldestDate = DateTime.Today.AddDays(-defaultAgeDays);

        if (args.Any(x => "--keepOneLatestOnly".Equals(x, StringComparison.OrdinalIgnoreCase)))
        {
            if (maxDaysArguments.Length > 0 || maxMonthsArguments.Length > 0)
            {
                Console.WriteLine("Warning: --keepOneLatestOnly takes precedence over --maxDays/--maxMonths.");
            }

            // Delete every version except the latest one, regardless of age.
            oldestDate = DateTime.MaxValue;
        }
        else if (maxDaysArguments.Length > 0)
        {
            if (!TryParseNonNegativeInt(maxDaysArguments[0], "--maxDays:", out var days))
            {
                return 1;
            }

            oldestDate = DateTime.Today.AddDays(-days);
        }
        else if (maxMonthsArguments.Length > 0)
        {
            if (!TryParseNonNegativeInt(maxMonthsArguments[0], "--maxMonths:", out var months))
            {
                return 1;
            }

            oldestDate = DateTime.Today.AddMonths(-months);
        }

        // Applied after the other options so they cannot silently reset it.
        if (args.Any(x => "--dontKeepLatestVersion".Equals(x, StringComparison.OrdinalIgnoreCase)))
        {
            keepAtLeastOneLatestVersion = false;
        }

        long size = CleanUpNugetPackages(keepAtLeastOneLatestVersion, oldestDate);
        size += CleanUpNugetPackageCache(oldestDate);

        Console.WriteLine();
        Console.WriteLine($"Package clean-up completed.");
        Console.WriteLine($"{FormatSize(size)} totally freed.");
        Console.WriteLine($"Press Enter to exit.");
        if (!Console.IsInputRedirected)
        {
            Console.ReadLine();
        }

        return _hadErrors ? 1 : 0;
    }

    private static bool IsKnownArgument(string arg)
    {
        return arg is "-h" or "-?" or "/h" or "/?"
            || "--keepOneLatestOnly".Equals(arg, StringComparison.OrdinalIgnoreCase)
            || "--dontKeepLatestVersion".Equals(arg, StringComparison.OrdinalIgnoreCase)
            || arg.StartsWith("--maxDays:", StringComparison.OrdinalIgnoreCase)
            || arg.StartsWith("--maxMonths:", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool TryParseNonNegativeInt(string argument, string prefix, out int value)
    {
        var raw = argument.Substring(prefix.Length);
        if (!int.TryParse(raw, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out value))
        {
            Console.WriteLine($"Error: invalid value '{raw}' for {prefix.TrimEnd(':')}. Expected a non-negative integer.");
            return false;
        }

        return true;
    }

    private static void PrintHelp()
    {
        Console.WriteLine($"Options:");
        Console.WriteLine($"-h show help");
        Console.WriteLine($"--keepOneLatestOnly to delete all older versions except the latest version (version age doesn't matter).");
        Console.WriteLine($"--maxDays:XXX to remove packages versions older than XXX days (180 days by default), except the latest version.");
        Console.WriteLine($"--maxMonths:XXX to remove packages versions older than XXX months, except the latest version.");
        Console.WriteLine($"--dontKeepLatestVersion - to delete the latest package versions too if they are older than maxDays/maxMonths.");
    }

    internal static string FormatSize(long bytes)
    {
        const double kilobyte = 1024;
        const double megabyte = kilobyte * 1024;
        const double gigabyte = megabyte * 1024;

        if (bytes >= gigabyte)
        {
            return $"{bytes / gigabyte:N1} GB";
        }

        if (bytes >= megabyte)
        {
            return $"{bytes / megabyte:N1} MB";
        }

        return $"{bytes / kilobyte:N1} KB";
    }

    internal static long CleanUpNugetPackages(bool keepAtLeastOneLatestVersion, DateTime oldestDate)
    {
        Console.WriteLine("\n===== Clean global-packages =====");

        var path = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        Console.WriteLine($"NUGET_PACKAGES={path}");
        path ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".nuget\packages");
        if (!Directory.Exists(path))
        {
            Console.WriteLine($"Directory '{path}' doesn't exist.");
            return 0;
        }

        Console.WriteLine($"global-packages path '{path}'");

        var packageFolders = Directory.GetDirectories(path);
        long size = 0;

        foreach (var packageFolder in packageFolders)
        {
            // NuGet puts DotnetCliToolReference packages under '.tools\<id>\<version>',
            // so this container needs one extra level of package folders.
            if (string.Equals(Path.GetFileName(packageFolder), ".tools", StringComparison.OrdinalIgnoreCase))
            {
                CleanToolPackageVersions(packageFolder, oldestDate, keepAtLeastOneLatestVersion, ref size);
                continue;
            }

            CleanVersionsInPackageFolder(packageFolder, oldestDate, keepAtLeastOneLatestVersion, ref size);
            DeleteFolderIfEmpty(packageFolder);
        }

        return size;
    }

    internal static void CleanToolPackageVersions(string toolsFolder, DateTime oldestDate, bool keepAtLeastOneLatestVersion, ref long size)
    {
        foreach (var toolPackageFolder in Directory.GetDirectories(toolsFolder))
        {
            CleanVersionsInPackageFolder(toolPackageFolder, oldestDate, keepAtLeastOneLatestVersion, ref size);
            DeleteFolderIfEmpty(toolPackageFolder);
        }
    }

    private static void DeleteFolderIfEmpty(string folder)
    {
        if (Directory.EnumerateDirectories(folder).Any() ||
            Directory.EnumerateFiles(folder).Any())
        {
            return;
        }

        try
        {
            Directory.Delete(folder);
        }
        catch (Exception ex)
        {
            _hadErrors = true;
            Console.WriteLine($"Error: cannot delete empty folder '{folder}': {ex.Message}");
        }
    }

    internal static void CleanVersionsInPackageFolder(string packageFolder, DateTime oldestDate, bool keepAtLeastOneLatestVersion, ref long size)
    {
        var versionFolders = Directory.GetDirectories(packageFolder)
            .OrderBy(x => Directory.GetCreationTime(x))
            .ToArray();

        var folderToKeep = keepAtLeastOneLatestVersion && versionFolders.Length > 0
            ? GetLatestVersionFolder(versionFolders)
            : null;

        foreach (var versionFolder in versionFolders)
        {
            // Keep the highest version, even if an older one failed to delete.
            if (folderToKeep != null &&
                string.Equals(versionFolder, folderToKeep, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var dirInfo = new DirectoryInfo(versionFolder);

            if (dirInfo.CreationTime < oldestDate)
            {
                long sizeOfFiles = GetDirectorySize(versionFolder);

                Console.WriteLine($"Deleting '{versionFolder}', created on {dirInfo.CreationTime:d}");
                try
                {
                    Directory.Delete(versionFolder, true);

                    size += sizeOfFiles;
                    Console.WriteLine($"{FormatSize(sizeOfFiles)} freed");
                }
                catch (Exception ex)
                {
                    _hadErrors = true;
                    Console.WriteLine("Error: " + ex.Message);
                }
            }
        }
    }

    internal static string GetLatestVersionFolder(string[] versionFolders)
    {
        var parsed = new List<(string Folder, PackageVersion Version)>(versionFolders.Length);
        foreach (var folder in versionFolders)
        {
            if (!PackageVersion.TryParse(Path.GetFileName(folder), out var version))
            {
                // Unrecognized names: keep the previous behaviour (newest folder wins).
                return versionFolders.OrderBy(x => Directory.GetCreationTime(x)).Last();
            }

            parsed.Add((folder, version!));
        }

        parsed.Sort((x, y) => y.Version.CompareTo(x.Version));
        return parsed[0].Folder;
    }

    /// <summary>
    /// Minimal NuGet/semver version used to choose the version folder to keep.
    /// Supports up to four numeric parts, prerelease labels and ignores build metadata.
    /// </summary>
    internal sealed class PackageVersion : IComparable<PackageVersion>
    {
        private readonly int[] _numbers;
        private readonly string[] _prerelease;

        private PackageVersion(int[] numbers, string[] prerelease)
        {
            _numbers = numbers;
            _prerelease = prerelease;
        }

        public static bool TryParse(string value, out PackageVersion? version)
        {
            version = null;
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            var metadataIndex = value.IndexOf('+');
            if (metadataIndex >= 0)
            {
                value = value.Substring(0, metadataIndex);
            }

            string[]? prerelease = null;
            var prereleaseIndex = value.IndexOf('-');
            if (prereleaseIndex >= 0)
            {
                var prereleasePart = value.Substring(prereleaseIndex + 1);
                prerelease = prereleasePart.Split('.');
                if (prerelease.Any(x => x.Length == 0))
                {
                    return false;
                }

                value = value.Substring(0, prereleaseIndex);
            }

            var parts = value.Split('.');
            if (parts.Length < 1 || parts.Length > 4)
            {
                return false;
            }

            var numbers = new int[4];
            for (var i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out numbers[i]))
                {
                    return false;
                }
            }

            version = new PackageVersion(numbers, prerelease ?? Array.Empty<string>());
            return true;
        }

        public int CompareTo(PackageVersion? other)
        {
            if (other is null)
            {
                return 1;
            }

            for (var i = 0; i < _numbers.Length; i++)
            {
                var result = _numbers[i].CompareTo(other._numbers[i]);
                if (result != 0)
                {
                    return result;
                }
            }

            // A stable version is newer than any prerelease of the same version.
            if (_prerelease.Length == 0)
            {
                return other._prerelease.Length == 0 ? 0 : 1;
            }

            if (other._prerelease.Length == 0)
            {
                return -1;
            }

            var count = Math.Min(_prerelease.Length, other._prerelease.Length);
            for (var i = 0; i < count; i++)
            {
                var result = ComparePrereleaseIdentifier(_prerelease[i], other._prerelease[i]);
                if (result != 0)
                {
                    return result;
                }
            }

            return _prerelease.Length.CompareTo(other._prerelease.Length);
        }

        private static int ComparePrereleaseIdentifier(string left, string right)
        {
            var leftIsNumeric = IsNumeric(left);
            var rightIsNumeric = IsNumeric(right);

            if (leftIsNumeric && rightIsNumeric)
            {
                // Compare arbitrarily long numeric identifiers without overflow.
                var leftNumber = left.TrimStart('0');
                var rightNumber = right.TrimStart('0');
                var result = leftNumber.Length.CompareTo(rightNumber.Length);
                return result != 0
                    ? result
                    : string.CompareOrdinal(leftNumber, rightNumber);
            }

            // Numeric identifiers have lower precedence than alphanumeric ones.
            if (leftIsNumeric)
            {
                return -1;
            }

            if (rightIsNumeric)
            {
                return 1;
            }

            return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsNumeric(string value)
        {
            foreach (var c in value)
            {
                if (c < '0' || c > '9')
                {
                    return false;
                }
            }

            return value.Length > 0;
        }
    }

    internal static long CleanUpNugetPackageCache(DateTime oldestDate)
    {
        Console.WriteLine("\n===== Clean http-cache =====");

        var path = Environment.GetEnvironmentVariable("NUGET_HTTP_CACHE_PATH");
        Console.WriteLine($"NUGET_HTTP_CACHE_PATH={path}");
        path ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"NuGet\v3-cache");
        if (!Directory.Exists(path))
        {
            Console.WriteLine($"Directory '{path}' doesn't exist");
            return 0;
        }

        Console.WriteLine($"http-cache path '{path}'");

        var packageFolders = Directory.GetDirectories(path);
        long size = 0;
        foreach (var packageFolder in packageFolders)
        {
            long sizeOfFiles = GetDirectoryStats(packageFolder, out var newestTimestamp);

            // Cache entries are refreshed in place, so the folder creation time
            // does not reflect how recently the source was used.
            if (newestTimestamp < oldestDate)
            {
                var lastUpdated = newestTimestamp == DateTime.MinValue
                    ? "unknown"
                    : newestTimestamp.ToString("d");

                Console.WriteLine($"Deleting '{packageFolder}', last updated on {lastUpdated}");
                try
                {
                    Directory.Delete(packageFolder, true);

                    size += sizeOfFiles;
                    Console.WriteLine($"{FormatSize(sizeOfFiles)} freed");
                }
                catch (Exception ex)
                {
                    _hadErrors = true;
                    Console.WriteLine("Error: " + ex.Message);
                }
            }
        }

        return size;
    }

    internal static long GetDirectorySize(string path)
    {
        return GetDirectoryStats(path, out _);
    }

    internal static long GetDirectoryStats(string path, out DateTime newestTimestamp)
    {
        long size = 0;
        newestTimestamp = DateTime.MinValue;
        try
        {
            foreach (var fileName in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var fileInfo = new FileInfo(fileName);
                    var timestamp = fileInfo.LastWriteTime > fileInfo.CreationTime
                        ? fileInfo.LastWriteTime
                        : fileInfo.CreationTime;
                    if (timestamp > newestTimestamp)
                    {
                        newestTimestamp = timestamp;
                    }

                    size += GetSizeOnDisk(fileName);
                }
                catch (Exception ex)
                {
                    // A locked or inaccessible file must not abort the whole clean-up.
                    Console.WriteLine($"  Cannot get size of '{fileName}': {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            // Unable to inspect the folder: treat it as fresh and keep it.
            newestTimestamp = DateTime.MaxValue;
            Console.WriteLine($"  Cannot enumerate '{path}': {ex.Message}");
        }

        return size;
    }

    internal static long GetClusterSize(string fileName)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(fileName)) ?? string.Empty;
        if (_clusterSizes.TryGetValue(root, out var cached))
        {
            return cached;
        }

        long clusterSize = 4096;
        if (GetDiskFreeSpace(root, out var sectorsPerCluster, out var bytesPerSector, out _, out _) &&
            sectorsPerCluster > 0 && bytesPerSector > 0)
        {
            clusterSize = (long)sectorsPerCluster * bytesPerSector;
        }

        _clusterSizes[root] = clusterSize;
        return clusterSize;
    }

    public static long GetSizeOnDisk(string fileName)
    {
        var clusterSize = GetClusterSize(fileName);

        var sizeLow = GetCompressedFileSizeAPI(fileName, out var sizeHigh);

        // On failure GetCompressedFileSize returns INVALID_FILE_SIZE (0xFFFFFFFF)
        // and sets the last error.
        if (sizeLow == uint.MaxValue)
        {
            var error = Marshal.GetLastWin32Error();
            if (error != 0)
            {
                throw new IOException($"GetCompressedFileSize failed for '{fileName}' (Win32 error {error}).");
            }
        }

        var size = ((long)sizeHigh << 32) | sizeLow;

        // Non-resident files occupy at least one whole cluster.
        var sizeOnDisk = (size + clusterSize - 1) / clusterSize * clusterSize;

        if (size > 0 && size < 800)
        {
            var fragmentCount = GetFragmentsCount(fileName);
            if (fragmentCount == 0)
            {
                sizeOnDisk = 0;
            }
        }

        return sizeOnDisk;
    }

    public static int GetFragmentsCount(string filename)
    {
        using var fileHandle = File.OpenRead(filename);
        return GetFragmentsCount(fileHandle.SafeFileHandle);
    }

    public static int GetFragmentsCount(SafeFileHandle fileHandle)
    {
        if (fileHandle.IsInvalid || fileHandle.IsClosed)
        {
            return -1;
        }

        const int ERROR_MORE_DATA = 234;
        const int ERROR_HANDLE_EOF = 38;

        int clusters = 0;
        uint pBytesReturned = 0;
        long startVcn = 0;
        long nextExpectedClusterAddress = -1;


        uint bufSize = (uint)Buffer.ByteLength(_bufferRetrievalPointers);
        // One long for ExtentCount/StartingVcn, then two longs per extent.
        int maxExtentCount = (_bufferRetrievalPointers.Length - 2) / 2;
        bool notEnoughBuffer;
        do
        {
            bool success = DeviceIoControlOutLong(fileHandle, // handle,
                589939, //EIOControlCode.FsctlGetRetrievalPointers,     // dwIoControlCode
                ref startVcn,                        // lpInBuffer
                (uint)Marshal.SizeOf(typeof(long)),                // nInBufferSize
                _bufferRetrievalPointers,        // output buffer
                bufSize, // (uint)buffer.Length * sizeof(char),      // size of output buffer
                ref pBytesReturned,   // number of bytes returned
                IntPtr.Zero // OVERLAPPED structure
            );

            int lastErr = Marshal.GetLastWin32Error();
            notEnoughBuffer = !success && lastErr == ERROR_MORE_DATA;

            if (success || notEnoughBuffer)
            {
                long prevVcn = _bufferRetrievalPointers[1];
                int count = (int)_bufferRetrievalPointers[0];
                if (count <= 1)
                {
                    return count;
                }

                if (count > maxExtentCount)
                {
                    count = maxExtentCount;
                }

                // try merge 
                for (int i = 0; i < count; i++)
                {
                    var i2 = (2 * i) + 2;
                    long nextVcn = _bufferRetrievalPointers[i2];
                    long lcn = _bufferRetrievalPointers[i2 + 1];
                    if (lcn != -1)
                    {
                        // merge the continues chain of clusters for compressed files if th chain has no logical holes between clusters.
                        if (lcn != nextExpectedClusterAddress)
                        {
                            clusters++;
                        }

                        nextExpectedClusterAddress = lcn + (nextVcn - prevVcn);
                    }

                    prevVcn = nextVcn;
                }

                startVcn = prevVcn;

                // Windows 10 fix - for exe-fiels compressed with Compact the buffer returns 1 pointer with lnc =-1
                // I'll return 1st item - count for it
                if (clusters == 0 && count > 0)
                {
                    return count;
                }
            }
            else if (lastErr != ERROR_HANDLE_EOF)
            {
                return -1;
            }
        }
        while (notEnoughBuffer);

        return clusters;
    }


    [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "GetCompressedFileSize", CharSet = CharSet.Unicode)]
    public static extern uint GetCompressedFileSizeAPI(string lpFileName, out uint lpFileSizeHigh);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool GetDiskFreeSpace(
        string lpRootPathName,
        out uint lpSectorsPerCluster,
        out uint lpBytesPerSector,
        out uint lpNumberOfFreeClusters,
        out uint lpTotalNumberOfClusters);

    [DllImport("Kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "DeviceIoControl")]// , System.Security.SuppressUnmanagedCodeSecurityAttribute( )]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeviceIoControlOutLong(SafeFileHandle hDevice, // IntPtr hDevice,
            uint ioControlCode,
            [In] ref long inBuffer,
            uint nInBufferSize,
            [MarshalAs(UnmanagedType.LPArray)]
            [Out] long[]? outBuffer,
            uint nOutBufferSize,
            ref uint pBytesReturned,
            IntPtr lpOverlapped);

}