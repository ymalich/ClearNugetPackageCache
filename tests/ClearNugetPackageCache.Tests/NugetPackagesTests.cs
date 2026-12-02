using System;
using System.IO;
using Xunit;

namespace ClearNugetPackageCache.Tests;

public class NugetPackagesTests : TestBase
{
    [Fact]
    public void Cleans_tools_container_one_level_deeper()
    {
        SetEmptyCaches();
        var oldTool = Dir.CreateVersion(Path.Combine("global-packages", ".tools", "dotnet-ef"), "1.0.0");
        var newTool = Dir.CreateVersion(Path.Combine("global-packages", ".tools", "dotnet-ef"), "2.0.0");
        var oldPackage = Dir.CreateVersion(Path.Combine("global-packages", "pkg"), "1.0.0");
        var newPackage = Dir.CreateVersion(Path.Combine("global-packages", "pkg"), "2.0.0");

        var size = Program.CleanUpNugetPackages(keepAtLeastOneLatestVersion: true, DateTime.Today);

        Assert.False(Directory.Exists(oldTool));
        Assert.True(Directory.Exists(newTool));
        Assert.False(Directory.Exists(oldPackage));
        Assert.True(Directory.Exists(newPackage));
        Assert.True(Directory.Exists(Path.Combine(PackagesPath, ".tools")));
        Assert.True(size > 0);
        Assert.False(Program._hadErrors);
    }

    [Fact]
    public void Package_ending_in_tools_is_not_treated_as_a_container()
    {
        SetEmptyCaches();
        var packageName = "system.diagnostics.tools";
        var oldVersion = Dir.CreateVersionFolder(Path.Combine("global-packages", packageName), "4.7.0", TestDirectory.Old);
        var newVersion = Dir.CreateVersionFolder(Path.Combine("global-packages", packageName), "4.7.1", TestDirectory.Old);
        var libFile = Path.Combine(newVersion, "lib", "netstandard2.0", "s.dll");
        TestDirectory.WriteFile(libFile, 2000);
        TestDirectory.SetCreationTime(newVersion, TestDirectory.Old);

        Program.CleanUpNugetPackages(keepAtLeastOneLatestVersion: true, DateTime.Today);

        Assert.False(Directory.Exists(oldVersion));
        Assert.True(Directory.Exists(newVersion));
        Assert.True(File.Exists(libFile));
        Assert.False(Program._hadErrors);
    }

    [Fact]
    public void Removes_empty_package_folder()
    {
        SetEmptyCaches();
        Dir.CreateVersion(Path.Combine("global-packages", "pkg"), "1.0.0");

        Program.CleanUpNugetPackages(keepAtLeastOneLatestVersion: false, DateTime.Today);

        Assert.False(Directory.Exists(Path.Combine(PackagesPath, "pkg")));
    }

    [Fact]
    public void Removes_empty_tools_packages_but_keeps_tools_container()
    {
        SetEmptyCaches();
        Dir.CreateVersion(Path.Combine("global-packages", ".tools", "ef"), "1.0.0");

        Program.CleanUpNugetPackages(keepAtLeastOneLatestVersion: false, DateTime.Today);

        Assert.False(Directory.Exists(Path.Combine(PackagesPath, ".tools", "ef")));
        Assert.True(Directory.Exists(Path.Combine(PackagesPath, ".tools")));
    }

    [Fact]
    public void Keeps_single_version_regardless_of_age()
    {
        SetEmptyCaches();
        var only = Dir.CreateVersion(Path.Combine("global-packages", "pkg"), "1.0.0");

        Program.CleanUpNugetPackages(keepAtLeastOneLatestVersion: true, DateTime.Today);

        Assert.True(Directory.Exists(only));
    }
}
