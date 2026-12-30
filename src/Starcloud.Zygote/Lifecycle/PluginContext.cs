using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.Abstractions.Events;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Services;
using Starcloud.Zygote.Communication;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.Logging;

namespace Starcloud.Zygote.Lifecycle;

public sealed class PluginContext : IPluginContext
{
    public PluginContext(
        PluginDescriptor descriptor,
        ServiceRegistry services,
        EventBus events,
        IPluginCommunication communication,
        PluginLoggerAdapter logger,
        string dataRoot)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(communication);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);

        Manifest = descriptor.Manifest;
        Services = new OwnedServiceRegistry(services, descriptor.Id);
        Events = events;
        Communication = communication;
        Log = logger;
        Paths = new PluginPaths(Path.Combine(dataRoot, "plugin-data", descriptor.Id), Path.Combine(dataRoot, "plugin-cache", descriptor.Id));
        Permissions = Manifest.Permissions.ToArray();
    }

    public PluginManifest Manifest { get; }

    public IServiceRegistry Services { get; }

    public IEventBus Events { get; }

    public IPluginCommunication Communication { get; }

    public IPluginLogger Log { get; }

    public IPluginPaths Paths { get; }

    public IReadOnlyCollection<string> Permissions { get; }

    private sealed class PluginPaths : IPluginPaths
    {
        public PluginPaths(string data, string cache)
        {
            Data = Path.GetFullPath(data);
            Cache = Path.GetFullPath(cache);
            Directory.CreateDirectory(Data);
            Directory.CreateDirectory(Cache);
        }

        public string Data { get; }

        public string Cache { get; }
    }

    private sealed class OwnedServiceRegistry : IServiceRegistry
    {
        private readonly ServiceRegistry _inner;
        private readonly string _ownerPluginId;

        public OwnedServiceRegistry(ServiceRegistry inner, string ownerPluginId)
        {
            _inner = inner;
            _ownerPluginId = ownerPluginId;
        }

        public void Register<TContract>(TContract instance, string? providerId = null, int priority = 0)
            where TContract : class
        {
            ArgumentNullException.ThrowIfNull(instance);
            _inner.RegisterContract(typeof(TContract), instance, providerId ?? _ownerPluginId, priority, _ownerPluginId);
        }

        public bool Unregister<TContract>(string providerId)
            where TContract : class =>
            _inner.Unregister<TContract>(providerId);

        public TContract Get<TContract>(string? providerId = null)
            where TContract : class =>
            _inner.Get<TContract>(providerId);

        public bool TryGet<TContract>(out TContract? service, string? providerId = null)
            where TContract : class =>
            _inner.TryGet(out service, providerId);

        public IReadOnlyList<TContract> GetAll<TContract>()
            where TContract : class =>
            _inner.GetAll<TContract>();
    }
}
