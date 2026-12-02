using System;
using System.Collections.Generic;
using System.IO;

namespace ClearNugetPackageCache.Tests;

/// <summary>
/// Captures console output and restores environment variables after each test,
/// because the tool reads both directly.
/// </summary>
public abstract class TestBase : IDisposable
{
    private readonly TextWriter _originalOut;
    private readonly TextReader _originalIn;
    private readonly Dictionary<string, string?> _environment = new Dictionary<string, string?>();

    protected TestDirectory Dir { get; }

    protected StringWriter Output { get; }

    protected string PackagesPath => Path.Combine(Dir.Root, "global-packages");

    protected string HttpCachePath => Path.Combine(Dir.Root, "http-cache");

    protected TestBase()
    {
        Program._hadErrors = false;

        _originalOut = Console.Out;
        _originalIn = Console.In;
        Output = new StringWriter();
        Console.SetOut(Output);
        Console.SetIn(new StringReader(string.Empty));

        Dir = new TestDirectory();
    }

    protected void SetEnvironment(string name, string? value)
    {
        if (!_environment.ContainsKey(name))
        {
            _environment[name] = Environment.GetEnvironmentVariable(name);
        }

        Environment.SetEnvironmentVariable(name, value);
    }

    /// <summary>
    /// Points NUGET_PACKAGES and NUGET_HTTP_CACHE_PATH to empty folders.
    /// </summary>
    protected void SetEmptyCaches()
    {
        Directory.CreateDirectory(PackagesPath);
        Directory.CreateDirectory(HttpCachePath);
        SetEnvironment("NUGET_PACKAGES", PackagesPath);
        SetEnvironment("NUGET_HTTP_CACHE_PATH", HttpCachePath);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetIn(_originalIn);

        foreach (var pair in _environment)
        {
            Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        }

        Dir.Dispose();
    }
}
