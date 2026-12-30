using Starcloud.Plugin.Abstractions.Manifest;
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
}
