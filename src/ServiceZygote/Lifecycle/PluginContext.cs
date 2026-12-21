using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Runtime;

namespace ServiceZygote.Lifecycle;

public sealed class PluginContext(
    PluginDescriptor descriptor,
    IServiceRegistry services,
    IEventBus events,
    string dataRoot,
    Action<string, string>? log = null) : IPluginContext
{
    private readonly List<IDisposable> _subscriptions = [];
    private bool _shutdown;

    public PluginManifest Manifest => descriptor.Manifest;
    public IServiceRegistry Services { get; } = services;
    public IEventBus Events { get; } = new PermissionGatedEventBus(events, descriptor.Manifest.Permissions, descriptor.Manifest.Id);
    public IPluginLogger Log { get; } = new PrefixLogger(descriptor.Manifest.Id, log);
    public IPluginPaths Paths { get; } = new PluginPaths(descriptor.Manifest.Id, dataRoot);
    public IReadOnlyCollection<string> Permissions { get; } = descriptor.Manifest.Permissions;

    internal void Track(IDisposable subscription) => _subscriptions.Add(subscription);

    internal void BeginShutdown()
    {
        if (_shutdown)
        {
            return;
        }
        _shutdown = true;
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }
        _subscriptions.Clear();
    }

    private sealed class PermissionGatedEventBus(IEventBus inner, IReadOnlyList<string> permissions, string pluginId) : IEventBus
    {
        private bool Has(string permission) =>
            permissions.Contains("*", StringComparer.Ordinal) || permissions.Contains(permission, StringComparer.Ordinal);

        public void Publish<TEvent>(TEvent payload) where TEvent : notnull => inner.Publish(payload);

        public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : notnull
        {
            if (!Has(ServicePermissions.Events))
            {
                throw new InvalidOperationException($"插件 {pluginId} 没有 {ServicePermissions.Events} 权限，不能订阅事件");
            }
            return inner.Subscribe(handler);
        }

        public int SubscriberCount<TEvent>() where TEvent : notnull => inner.SubscriberCount<TEvent>();
    }

    private sealed class PrefixLogger(string pluginId, Action<string, string>? log) : IPluginLogger
    {
        public void Info(string message) => log?.Invoke(pluginId, message);

        public void Warn(string message) => log?.Invoke(pluginId, $"警告：{message}");

        public void Error(string message, Exception? exception = null) =>
            log?.Invoke(pluginId, exception is null ? $"错误：{message}" : $"错误：{message}（{exception.Message}）");
    }

    private sealed class PluginPaths : IPluginPaths
    {
        public PluginPaths(string pluginId, string dataRoot)
        {
            Data = Path.Combine(dataRoot, "plugin-data", pluginId);
            Cache = Path.Combine(dataRoot, "plugin-cache", pluginId);
            Directory.CreateDirectory(Data);
            Directory.CreateDirectory(Cache);
        }

        public string Data { get; }
        public string Cache { get; }
    }
}
