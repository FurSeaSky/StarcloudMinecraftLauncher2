using System.Collections.Concurrent;
using Starcloud.Plugin.Abstractions.Services;

namespace Starcloud.Zygote.Communication;

public sealed class ServiceRegistry : IServiceRegistry
{
    private readonly ConcurrentDictionary<(Type Contract, string ProviderId), ServiceRegistration> _registrations = new();
    private string _currentOwner = "unknown";

    public void SetOwner(string ownerPluginId) => _currentOwner = ownerPluginId;

    public void Register<TContract>(TContract instance, string? providerId = null, int priority = 0)
        where TContract : class
    {
        ArgumentNullException.ThrowIfNull(instance);
        RegisterContract(typeof(TContract), instance, providerId ?? _currentOwner, priority, _currentOwner);
    }

    public void RegisterContract(Type contract, object instance, string providerId, int priority, string ownerPluginId)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(instance);

        if (!contract.IsInterface)
        {
            throw new ArgumentException($"契约必须是接口：{contract.Name}（契约按能力切，不按具体类切）。", nameof(contract));
        }

        if (!contract.IsInstanceOfType(instance))
        {
            throw new ArgumentException($"实现 {instance.GetType().Name} 未实现契约 {contract.Name}。", nameof(instance));
        }

        _registrations[(contract, providerId)] = new ServiceRegistration(contract, providerId, priority, instance, ownerPluginId);
    }

    public bool Unregister<TContract>(string providerId)
        where TContract : class =>
        _registrations.TryRemove((typeof(TContract), providerId), out _);

    public TContract Get<TContract>(string? providerId = null)
        where TContract : class
    {
        if (!TryGet<TContract>(out var service, providerId) || service is null)
        {
            throw new InvalidOperationException(
                providerId is null
                    ? $"没有已注册的服务：{typeof(TContract).Name}。"
                    : $"没有已注册的服务：{typeof(TContract).Name}（提供方 {providerId}）。");
        }

        return service;
    }

    public bool TryGet<TContract>(out TContract? service, string? providerId = null)
        where TContract : class
    {
        var contract = typeof(TContract);
        var matches = _registrations.Values
            .Where(r => r.Contract == contract && (providerId is null || r.ProviderId == providerId))
            .OrderByDescending(r => r.Priority)
            .ThenBy(r => r.ProviderId, StringComparer.Ordinal)
            .ToList();

        if (matches.Count == 0)
        {
            service = null;
            return false;
        }

        service = (TContract)matches[0].Instance;
        return true;
    }

    public IReadOnlyList<TContract> GetAll<TContract>()
        where TContract : class
    {
        var contract = typeof(TContract);
        return _registrations.Values
            .Where(r => r.Contract == contract)
            .OrderByDescending(r => r.Priority)
            .ThenBy(r => r.ProviderId, StringComparer.Ordinal)
            .Select(r => (TContract)r.Instance)
            .ToList();
    }

    public IReadOnlyList<ServiceRegistration> Snapshot() => _registrations.Values.ToArray();

    public int UnregisterByProvider(string ownerPluginId)
    {
        var removed = 0;
        foreach (var pair in _registrations)
        {
            if (pair.Value.OwnerPluginId == ownerPluginId && _registrations.TryRemove(pair.Key, out _))
            {
                removed++;
            }
        }

        return removed;
    }
}
