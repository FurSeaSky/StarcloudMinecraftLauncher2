using System.Runtime.Versioning;
using Starcloud.Zygote.Bootstrap;
using Starcloud.Zygote.Manifest;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.enums;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class PathSecurityTests
{
    private const string HelperDllName = "Starcloud.Zygote.Core.Tests.HelperPlugin.dll";

    [Fact]
    public async Task Initialize_AcceptsRelativeEntryInsidePluginDirectory()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = CreatePluginDirectory(root, "helper");
        CopyHelperDll(pluginDir);
        WriteManifest(pluginDir, "helper-plugin", HelperDllName);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        Assert.Empty(host.InvalidPlugins);
        var descriptor = Assert.Single(host.Plan.Order);
        Assert.Equal("helper-plugin", descriptor.Id);
        Assert.EndsWith(Path.Combine("plugins", "helper", HelperDllName), descriptor.RuntimeEntryPath, StringComparison.Ordinal);
        Assert.True(File.Exists(descriptor.RuntimeEntryPath));
    }

    [Fact]
    public async Task Initialize_RejectsRelativeParentEscape()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = CreatePluginDirectory(root, "helper");
        CopyHelperDll(pluginDir);
        CopyHelperDll(Path.Combine(root, "plugins"));
        WriteManifest(pluginDir, "helper-plugin", "../" + HelperDllName);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        var invalid = AssertRejected(host);
        Assert.Contains("逃逸", invalid.Error);
        Assert.DoesNotContain(host.Plan.Order, d => d.Id == "helper-plugin");
    }

    [Fact]
    public async Task Initialize_RejectsAbsoluteEntryOutsidePluginDirectory()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = CreatePluginDirectory(root, "helper");
        CopyHelperDll(pluginDir);
        var outsideDir = Path.Combine(root, "outside");
        Directory.CreateDirectory(outsideDir);
        CopyHelperDll(outsideDir);
        var outsideDll = Path.Combine(outsideDir, HelperDllName);
        WriteManifest(pluginDir, "helper-plugin", outsideDll);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        var invalid = AssertRejected(host);
        Assert.Contains("逃逸", invalid.Error);
        Assert.DoesNotContain(host.Plan.Order, d => d.Id == "helper-plugin");
    }

    [UnixFact]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    public async Task Initialize_RejectsSymlinkEntryPointingOutsidePluginDirectory()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = CreatePluginDirectory(root, "helper");
        var outsideDir = Path.Combine(root, "outside");
        Directory.CreateDirectory(outsideDir);
        CopyHelperDll(outsideDir);
        var linkPath = Path.Combine(pluginDir, "entry.dll");
        File.CreateSymbolicLink(linkPath, Path.Combine(outsideDir, HelperDllName));
        WriteManifest(pluginDir, "helper-plugin", "entry.dll");

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        var invalid = AssertRejected(host);
        Assert.Contains("符号链接", invalid.Error);
        Assert.DoesNotContain(host.Plan.Order, d => d.Id == "helper-plugin");
    }

    [UnixFact]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    public async Task Initialize_RejectsSymlinkedSubdirectoryPointingOutsidePluginDirectory()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = CreatePluginDirectory(root, "helper");
        var outsideDir = Path.Combine(root, "outside");
        Directory.CreateDirectory(outsideDir);
        CopyHelperDll(outsideDir);
        Directory.CreateSymbolicLink(Path.Combine(pluginDir, "lib"), outsideDir);
        WriteManifest(pluginDir, "helper-plugin", Path.Combine("lib", HelperDllName));

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        var invalid = AssertRejected(host);
        Assert.Contains("符号链接", invalid.Error);
        Assert.DoesNotContain(host.Plan.Order, d => d.Id == "helper-plugin");
    }

    [UnixFact]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    public async Task Initialize_AllowsSymlinkEntryPointingInsidePluginDirectory()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = CreatePluginDirectory(root, "helper");
        CopyHelperDll(pluginDir);
        var target = Path.Combine(pluginDir, HelperDllName);
        var linkPath = Path.Combine(pluginDir, "entry.dll");
        File.CreateSymbolicLink(linkPath, target);
        WriteManifest(pluginDir, "helper-plugin", "entry.dll");

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        Assert.Empty(host.InvalidPlugins);
        var descriptor = Assert.Single(host.Plan.Order);
        Assert.EndsWith(Path.Combine("plugins", "helper", HelperDllName), descriptor.RuntimeEntryPath, StringComparison.Ordinal);
        Assert.True(File.Exists(descriptor.RuntimeEntryPath));

        await host.StartAsync();
        var status = Assert.Single(host.Statuses);
        Assert.Equal(PluginState.Started, status.State);

        var call = await host.Hub.CallAsync("tester", "helper.greeting", "greet", "world", CancellationToken.None);
        Assert.True(call.Success);
        Assert.Equal("world", call.Result);
    }

    [Fact]
    public async Task Initialize_RejectsMissingEntryFileBeforeDependencyResolution()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = CreatePluginDirectory(root, "missing");
        WriteManifest(pluginDir, "missing-plugin", "missing.dll");

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        var invalid = AssertRejected(host);
        Assert.Contains("不存在", invalid.Error);
        Assert.DoesNotContain(host.Plan.Order, descriptor => descriptor.Id == "missing-plugin");
    }

    [UnixFact]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    public async Task Initialize_RejectsPluginDirectoryThatIsASymlink()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var realDir = Path.Combine(root, "real-helper");
        Directory.CreateDirectory(realDir);
        CopyHelperDll(realDir);
        WriteManifest(realDir, "helper-plugin", HelperDllName);
        var pluginsDir = Path.Combine(root, "plugins");
        Directory.CreateDirectory(pluginsDir);
        Directory.CreateSymbolicLink(Path.Combine(pluginsDir, "helper"), realDir);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        var invalid = AssertRejected(host);
        Assert.Contains("符号链接", invalid.Error);
        Assert.DoesNotContain(host.Plan.Order, d => d.Id == "helper-plugin");
    }

    private static ZygoteHost CreateHost(string root, ZygoteTestLogger logger) =>
        new(logger, new ZygoteOptions(new[] { Path.Combine(root, "plugins") }, root));

    private static string CreatePluginDirectory(string root, string directoryName)
    {
        var pluginDir = Path.Combine(root, "plugins", directoryName);
        Directory.CreateDirectory(pluginDir);
        return pluginDir;
    }

    private static void CopyHelperDll(string directory)
    {
        var helperDll = Path.Combine(AppContext.BaseDirectory, HelperDllName);
        Assert.True(File.Exists(helperDll), $"helper plugin missing: {helperDll}");
        File.Copy(helperDll, Path.Combine(directory, HelperDllName), overwrite: true);
    }

    private static void WriteManifest(string pluginDir, string id, string entry) =>
        File.WriteAllText(Path.Combine(pluginDir, ZygoteManifestReader.ManifestFileName), $$"""
        {
          "id": "{{id}}",
          "name": "Helper",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "{{entry.Replace("\\", "\\\\")}}" }
        }
        """);

    private static PluginStatus AssertRejected(ZygoteHost host)
    {
        var invalid = Assert.Single(host.InvalidPlugins);
        Assert.Equal(PluginState.ManifestInvalid, invalid.State);
        Assert.NotNull(invalid.Error);
        return invalid;
    }
}
