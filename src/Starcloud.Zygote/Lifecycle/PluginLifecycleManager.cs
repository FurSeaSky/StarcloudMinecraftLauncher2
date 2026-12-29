using System.Diagnostics;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Zygote.Communication;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.enums;
using Starcloud.Zygote.Logging;
using Starcloud.Zygote.Logging.Intf;
using Starcloud.Zygote.Runtime;

namespace Starcloud.Zygote.Lifecycle;

public sealed class PluginLifecycleManager
{
    private sealed record RunningPlugin(PluginDescriptor Descriptor, IPlugin Plugin, LoadedPlugin Loaded);

    private readonly IZygoteLogger _logger;
    private readonly ServiceRegistry _services;
    private readonly EventBus _events;
    private readonly CommunicationHub _hub;
    private readonly CSharpPluginLoader _loader;
    private readonly string _dataRoot;
    private readonly List<RunningPlugin> _running = new();

    public PluginLifecycleManager(
        IZygoteLogger logger,
        ServiceRegistry services,
        EventBus events,
        CommunicationHub hub,
        string dataRoot)
    {
        _logger = logger;
        _services = services;
        _events = events;
        _hub = hub;
        _loader = new CSharpPluginLoader(logger);
        _dataRoot = dataRoot;
    }

    public async Task<PluginStatus> StartPluginAsync(PluginDescriptor descriptor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var pluginId = descriptor.Id;
        var version = descriptor.Manifest.Version;
        var stopwatch = Stopwatch.StartNew();
        var stage = PluginState.LoadFailed;
        LoadedPlugin? loaded = null;

        try
        {
            if (descriptor.Manifest.RuntimeType != PluginRuntimeType.DotNet)
            {
                _logger.Warn($"插件 {pluginId} 需要运行时 {descriptor.Manifest.RuntimeType}，当前尚未接入。");
                return new PluginStatus(
                    pluginId,
                    version,
                    PluginState.RuntimeUnavailable,
                    $"暂不支持运行时 {descriptor.Manifest.RuntimeType}。",
                    stopwatch.Elapsed.TotalMilliseconds);
            }

            _logger.Info($"加载插件：{pluginId} {version}（入口 {descriptor.RuntimeEntryPath}）。");
            loaded = _loader.Load(descriptor);
            _logger.Debug($"插件已加载：{pluginId} [{PluginState.Loaded}]。");

            stage = PluginState.InitializeFailed;
            var context = new PluginContext(
                descriptor,
                _services,
                _events,
                _hub.CreatePluginCommunication(pluginId),
                new PluginLoggerAdapter(_logger, pluginId),
                _dataRoot);
            await loaded.Plugin.InitializeAsync(context, cancellationToken).ConfigureAwait(false);
            _logger.Debug($"插件已初始化：{pluginId} [{PluginState.Initialized}]。");

            stage = PluginState.StartFailed;
            await loaded.Plugin.StartAsync(cancellationToken).ConfigureAwait(false);

            _running.Add(new RunningPlugin(descriptor, loaded.Plugin, loaded));
            loaded = null;
            stopwatch.Stop();
            _logger.Info($"插件已启动：{pluginId} {version}，耗时 {stopwatch.Elapsed.TotalMilliseconds:F1} ms。");
            return new PluginStatus(pluginId, version, PluginState.Started, null, stopwatch.Elapsed.TotalMilliseconds);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.Error($"插件 {pluginId} {Describe(stage)}。", ex);
            await CleanupFailedAsync(pluginId, loaded).ConfigureAwait(false);
            return new PluginStatus(pluginId, version, stage, ex.Message, stopwatch.Elapsed.TotalMilliseconds);
        }
    }

    public async Task StopAllAsync(CancellationToken cancellationToken)
    {
        for (var i = _running.Count - 1; i >= 0; i--)
        {
            var running = _running[i];
            await StopPluginAsync(running, cancellationToken).ConfigureAwait(false);
        }

        _running.Clear();
    }

    private async Task StopPluginAsync(RunningPlugin running, CancellationToken cancellationToken)
    {
        var pluginId = running.Descriptor.Id;
        _logger.Info($"停止插件：{pluginId}。");
        try
        {
            await running.Plugin.StopAsync(cancellationToken).ConfigureAwait(false);
            _logger.Info($"插件已停止：{pluginId}。");
        }
        catch (Exception ex)
        {
            _logger.Error($"插件 {pluginId} 停止失败。", ex);
        }
        finally
        {
            UnregisterPluginArtifacts(pluginId);
            running.Loaded.Dispose();
        }
    }

    private async Task CleanupFailedAsync(string pluginId, LoadedPlugin? loaded)
    {
        try
        {
            if (loaded is not null)
            {
                await loaded.Plugin.StopAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"清理失败插件 {pluginId} 时停止异常：{ex.Message}");
        }
        finally
        {
            UnregisterPluginArtifacts(pluginId);
            loaded?.Dispose();
        }
    }

    private void UnregisterPluginArtifacts(string pluginId)
    {
        var services = _services.UnregisterByProvider(pluginId);
        _hub.UnregisterPluginOperations(pluginId);
        var topics = _hub.UnsubscribePluginTopics(pluginId);
        _logger.Debug($"插件 {pluginId} 清理完成：服务 {services} 个，主题订阅 {topics} 个。");
    }

    private static string Describe(PluginState state) => state switch
    {
        PluginState.LoadFailed => "加载失败",
        PluginState.InitializeFailed => "初始化失败",
        PluginState.StartFailed => "启动失败",
        _ => "执行失败",
    };
}
