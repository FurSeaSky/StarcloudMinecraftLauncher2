using Starcloud.Plugin.Abstractions.Lifecycle;

namespace ServiceZygote.Lifecycle;

public sealed class ServiceRegistry : IServiceRegistry
{
    private readonly List<ServiceRegistration> _registrations = [];
    private readonly object _gate = new();

    public IReadOnlyList<ServiceRegistration> Snapshot
    {
        get
        {
            lock (_gate)
            {
                return _registrations.ToArray();
            }
        }
    }

    public void Register<TContract>(TContract instance, int priority = 0) where TContract : class =>
        Register(typeof(TContract), instance, "kernel", priority);

    public void Register(Type contract, object instance, string providerId, int priority = 0)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(instance);
        if (!contract.IsInterface)
        {
            throw new InvalidOperationException($"契约必须是接口：{contract.Name}（契约按能力切，不按具体类切）");
        }
        if (!contract.IsInstanceOfType(instance))
        {
            throw new InvalidOperationException($"实现 {instance.GetType().Name} 未实现契约 {contract.Name}");
        }

        lock (_gate)
        {
            _registrations.RemoveAll(r => r.Contract == contract && r.ProviderId == providerId);
            _registrations.Add(new ServiceRegistration(contract, providerId, priority, instance));
        }
    }

    public bool TryGet<TContract>(out TContract? instance) where TContract : class
    {
        lock (_gate)
        {
            for (var i = _registrations.Count - 1; i >= 0; i--)
            {
                if (_registrations[i].Contract == typeof(TContract) && _registrations[i].Instance is TContract typed)
                {
                    instance = typed;
                    return true;
                }
            }
        }
        instance = null;
        return false;
    }

    public TContract Get<TContract>() where TContract : class
    {
        if (TryGet<TContract>(out var instance))
        {
            return instance!;
        }
        throw new InvalidOperationException($"没有注册契约 {typeof(TContract).Name}");
    }

    public IReadOnlyList<TContract> GetAll<TContract>() where TContract : class
    {
        lock (_gate)
        {
            return _registrations
                .Where(r => r.Contract == typeof(TContract) && r.Instance is TContract)
                .OrderByDescending(r => r.Priority)
                .Select(r => (TContract)r.Instance)
                .ToArray();
        }
    }

    public void UnregisterByProvider(string providerId)
    {
        lock (_gate)
        {
            _registrations.RemoveAll(r => r.ProviderId == providerId);
        }
    }

    public ServiceRegistration? Resolve(Type contract)
    {
        lock (_gate)
        {
            for (var i = _registrations.Count - 1; i >= 0; i--)
            {
                if (_registrations[i].Contract == contract)
                {
                    return _registrations[i];
                }
            }
        }
        return null;
    }
}
