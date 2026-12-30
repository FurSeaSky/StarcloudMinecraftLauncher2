using System.Diagnostics;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.BasePlugin;
using Starcloud.Plugin.TestPlugin;
using Starcloud.Zygote.Bootstrap;
using Starcloud.Zygote.Communication;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.enums;
using Starcloud.Zygote.Lifecycle;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class LifecycleTests
{
    [Fact]
    public async Task StartAsync_LoadsBasePluginRegistersServiceAndStopsInReverse()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = Path.Combine(root, "plugins", "helper");
        Directory.CreateDirectory(pluginDir);
        var helperDll = Path.Combine(AppContext.BaseDirectory, "Starcloud.Zygote.Core.Tests.HelperPlugin.dll");
        Assert.True(File.Exists(helperDll), $"helper plugin missing: {helperDll}");
        File.Copy(helperDll, Path.Combine(pluginDir, "Starcloud.Zygote.Core.Tests.HelperPlugin.dll"));
        File.WriteAllText(Path.Combine(pluginDir, "plugin.json"), """
        {
          "id": "helper-plugin",
          "name": "Helper",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """);

        var logger = new ZygoteTestLogger();
        await using var host = new ZygoteHost(logger, new ZygoteOptions(new[] { Path.Combine(root, "plugins") }, root));
        host.Initialize();
        await host.StartAsync();

        Assert.Single(host.Statuses);
        Assert.Equal(PluginState.Started, host.Statuses[0].State);
        Assert.Contains("helper-plugin", host.Report);

        var call = await host.Hub.CallAsync("tester", "helper.greeting", "greet", "world", CancellationToken.None);
        Assert.True(call.Success);
        Assert.Equal("world", call.Result);

        await host.StopAllAsync();
        Assert.Contains(logger.Entries, e => e.Message.Contains("插件已停止：helper-plugin"));
    }

    [Fact]
    public async Task StartAsync_LoadsConcreteTestPluginAndExercisesLifecycleAndCommunication()
    {
        Assert.True(typeof(BasePlugin).IsAbstract);
        Assert.False(typeof(TestPlugin).IsAbstract);

        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = Path.Combine(root, "plugins", "test-plugin");
        Directory.CreateDirectory(pluginDir);

        var pluginAssembly = Path.Combine(AppContext.BaseDirectory, "Starcloud.Plugin.TestPlugin.dll");
        Assert.True(File.Exists(pluginAssembly), $"test plugin assembly missing: {pluginAssembly}");
        File.Copy(pluginAssembly, Path.Combine(pluginDir, "Starcloud.Plugin.TestPlugin.dll"));
        var basePluginAssembly = Path.Combine(AppContext.BaseDirectory, "Starcloud.Plugin.BasePlugin.dll");
        Assert.True(File.Exists(basePluginAssembly), $"base plugin assembly missing: {basePluginAssembly}");
        File.Copy(basePluginAssembly, Path.Combine(pluginDir, "Starcloud.Plugin.BasePlugin.dll"));
        File.Copy(
            Path.Combine(AppContext.BaseDirectory, "TestPlugin.plugin.json"),
            Path.Combine(pluginDir, "plugin.json"));

        var logger = new ZygoteTestLogger();
        await using var host = new ZygoteHost(logger, new ZygoteOptions(new[] { Path.Combine(root, "plugins") }, root));
        host.Initialize();
        await host.StartAsync();

        var status = Assert.Single(host.Statuses);
        Assert.Equal(PluginState.Started, status.State);
        Assert.Contains("starcloud.test-plugin", host.Report);
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("TestPlugin 初始化"));
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("TestPlugin 启动"));

        var call = await host.Hub.CallAsync(
            "test-runner",
            "starcloud.test-plugin",
            "echo",
            "zygote-ok",
            CancellationToken.None);
        Assert.True(call.Success);
        Assert.Equal("zygote-ok", call.Result);

        await host.StopAllAsync();
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("TestPlugin 停止"));
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("插件已停止：starcloud.test-plugin"));
    }
}
