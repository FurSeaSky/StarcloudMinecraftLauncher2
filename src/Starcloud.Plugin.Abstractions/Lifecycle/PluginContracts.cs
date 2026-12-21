using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Plugin.Abstractions.Lifecycle;

public interface IPlugin
{
    Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken = default);
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}

public abstract class PluginBase : IPlugin
{
    protected IPluginContext Context { get; private set; } = null!;

    public virtual Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken = default)
    {
        Context = context;
        return Task.CompletedTask;
    }

    public virtual Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public virtual Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public interface IPluginContext
{
    PluginManifest Manifest { get; }
    IServiceRegistry Services { get; }
    IEventBus Events { get; }
    IPluginLogger Log { get; }
    IPluginPaths Paths { get; }
    IReadOnlyCollection<string> Permissions { get; }
}

public interface IPluginLogger
{
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? exception = null);
}

public interface IPluginPaths
{
    string Data { get; }
    string Cache { get; }
}

public interface IServiceRegistry
{
    void Register<TContract>(TContract instance, int priority = 0) where TContract : class;
    void Register(Type contract, object instance, string providerId, int priority = 0);
    bool TryGet<TContract>(out TContract? instance) where TContract : class;
    TContract Get<TContract>() where TContract : class;
    IReadOnlyList<TContract> GetAll<TContract>() where TContract : class;
    IReadOnlyList<ServiceRegistration> Snapshot { get; }
}

public sealed record ServiceRegistration(Type Contract, string ProviderId, int Priority, object Instance);

public interface IEventBus
{
    void Publish<TEvent>(TEvent payload) where TEvent : notnull;
    IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : notnull;
    int SubscriberCount<TEvent>() where TEvent : notnull;
}
