using Starcloud.Plugin.Abstractions.Lifecycle;
using PluginBase = Starcloud.Plugin.BasePlugin.BasePlugin;

namespace Starcloud.Plugin.TestPlugin;

/// <summary>
/// 用于验证插件发现、加载、生命周期和通信链路的最小真实插件。
/// </summary>
public sealed class TestPlugin : PluginBase
{
    protected override Task OnInitializeAsync(IPluginContext context, CancellationToken cancellationToken)
    {
        Logger.Info("TestPlugin 初始化。");
        context.Communication.RegisterOperation(
            "starcloud.test-plugin",
            "echo",
            (payload, _) => Task.FromResult<string?>(payload));
        return Task.CompletedTask;
    }

    protected override Task OnStartAsync(CancellationToken cancellationToken)
    {
        Logger.Info("TestPlugin 启动。");
        return Task.CompletedTask;
    }

    protected override Task OnStopAsync(CancellationToken cancellationToken)
    {
        Logger.Info("TestPlugin 停止。");
        return Task.CompletedTask;
    }
}
