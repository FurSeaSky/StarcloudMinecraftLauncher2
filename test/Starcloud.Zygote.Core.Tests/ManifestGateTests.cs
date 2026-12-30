using Starcloud.Zygote.Bootstrap;
using Starcloud.Zygote.Manifest;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.enums;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class ManifestGateTests
{
    private const string HelperDllName = "Starcloud.Zygote.Core.Tests.HelperPlugin.dll";

    [Fact]
    public async Task Initialize_AcceptsValidManifestAndLoadsPlugin()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        CreatePlugin(root, "helper", """
        {
          "id": "helper-plugin",
          "name": "Helper",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """, copyHelperDll: true);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        Assert.Empty(host.InvalidPlugins);
        var descriptor = Assert.Single(host.Plan.Order);
        Assert.Equal("helper-plugin", descriptor.Id);

        await host.StartAsync();
        var status = Assert.Single(host.Statuses);
        Assert.Equal(PluginState.Started, status.State);
    }

    [Fact]
    public async Task Initialize_RejectsInvalidPluginId()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        CreatePlugin(root, "bad-id", """
        {
          "id": "Bad Id",
          "name": "Bad",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """, copyHelperDll: true);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        AssertRejected(host, "id");
    }

    [Fact]
    public async Task Initialize_RejectsUnsupportedApiVersion()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        CreatePlugin(root, "bad-api", """
        {
          "id": "bad-api",
          "name": "BadApi",
          "version": "1.0.0",
          "apiVersion": "2",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """, copyHelperDll: true);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        AssertRejected(host, "apiVersion");
    }

    [Fact]
    public async Task Initialize_RejectsInvalidRuntimeType()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        CreatePlugin(root, "bad-runtime", """
        {
          "id": "bad-runtime",
          "name": "BadRuntime",
          "version": "1.0.0",
          "runtime": { "type": "lua", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """, copyHelperDll: true);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        AssertRejected(host, "runtime.type");
    }

    [Fact]
    public async Task Initialize_RejectsMissingRequiredField()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        CreatePlugin(root, "missing-name", """
        {
          "id": "missing-name",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """, copyHelperDll: true);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        AssertRejected(host, "name");
    }

    [Fact]
    public async Task Initialize_RejectsInvalidDependencyVersionRange()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        CreatePlugin(root, "bad-dependency", """
        {
          "id": "bad-dependency",
          "name": "BadDependency",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" },
          "dependencies": {
            "required": [ { "id": "base", "versionRange": "not-a-range" } ]
          }
        }
        """, copyHelperDll: true);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        AssertRejected(host, "dependencies.required");
    }

    [Fact]
    public async Task Initialize_RejectsManifestWithErrorsEvenWhenManifestObjectIsNotNull()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = CreatePlugin(root, "field-error", """
        {
          "id": "field-error",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """, copyHelperDll: true);

        var read = ZygoteManifestReader.Read(Path.Combine(pluginDir, ZygoteManifestReader.ManifestFileName));
        Assert.NotNull(read.Manifest);
        Assert.NotEmpty(read.Errors);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        AssertRejected(host, "name");
        Assert.DoesNotContain(logger.Entries, e => e.Message.Contains("插件清单有效：field-error"));
    }

    [Fact]
    public async Task Initialize_RejectsInvalidJsonManifestAndKeepsDiagnostics()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        CreatePlugin(root, "bad-json", "{ not valid json", copyHelperDll: true);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        AssertRejected(host, "插件清单 JSON 无效");
    }

    [Fact]
    public async Task Initialize_IsolatesValidPluginFromInvalidPlugin()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        CreatePlugin(root, "helper", """
        {
          "id": "helper-plugin",
          "name": "Helper",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """, copyHelperDll: true);
        CreatePlugin(root, "bad", """
        {
          "id": "bad-plugin",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """, copyHelperDll: true);

        var logger = new ZygoteTestLogger();
        await using var host = CreateHost(root, logger);
        host.Initialize();

        var invalid = Assert.Single(host.InvalidPlugins);
        Assert.Equal(PluginState.ManifestInvalid, invalid.State);
        Assert.Contains("name", invalid.Error);

        var descriptor = Assert.Single(host.Plan.Order);
        Assert.Equal("helper-plugin", descriptor.Id);
        Assert.Contains("helper-plugin", host.Report);

        await host.StartAsync();
        var status = Assert.Single(host.Statuses);
        Assert.Equal(PluginState.Started, status.State);

        var call = await host.Hub.CallAsync("tester", "helper.greeting", "greet", "world", CancellationToken.None);
        Assert.True(call.Success);
        Assert.Equal("world", call.Result);
    }

    private static ZygoteHost CreateHost(string root, ZygoteTestLogger logger) =>
        new(logger, new ZygoteOptions(new[] { Path.Combine(root, "plugins") }, root));

    private static string CreatePlugin(string root, string directoryName, string manifestJson, bool copyHelperDll)
    {
        var pluginDir = Path.Combine(root, "plugins", directoryName);
        Directory.CreateDirectory(pluginDir);
        if (copyHelperDll)
        {
            var helperDll = Path.Combine(AppContext.BaseDirectory, HelperDllName);
            Assert.True(File.Exists(helperDll), $"helper plugin missing: {helperDll}");
            File.Copy(helperDll, Path.Combine(pluginDir, HelperDllName), overwrite: true);
        }

        File.WriteAllText(Path.Combine(pluginDir, ZygoteManifestReader.ManifestFileName), manifestJson);
        return pluginDir;
    }

    private static void AssertRejected(ZygoteHost host, string expectedErrorFragment)
    {
        var invalid = Assert.Single(host.InvalidPlugins);
        Assert.Equal(PluginState.ManifestInvalid, invalid.State);
        Assert.NotNull(invalid.Error);
        Assert.Contains(expectedErrorFragment, invalid.Error);
        Assert.Empty(host.Plan.Order);
        Assert.DoesNotContain(host.Plan.Order, d => d.Manifest is not null && d.Manifest.RuntimeEntry.Length > 0 && invalid.PluginId == d.Id);
    }
}
