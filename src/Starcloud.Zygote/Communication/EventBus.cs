using System.Collections.Concurrent;
using Starcloud.Plugin.Abstractions.Events;
using Starcloud.Zygote.Logging;
using Starcloud.Zygote.Logging.Intf;

namespace Starcloud.Zygote.Communication;

public sealed class EventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, List<Subscription>> _subscriptions = new();
    private readonly IZygoteLogger _logger;
    private readonly object _gate = new();

    public EventBus(IZygoteLogger logger)
    {
        _logger = logger;
    }

    public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var subscription = new Subscription(typeof(TEvent), message => handler((TEvent)message!));
        var list = _subscriptions.GetOrAdd(typeof(TEvent), static _ => new List<Subscription>());
        lock (_gate)
        {
            list.Add(subscription);
        }

        _logger.Trace($"事件订阅已注册：{typeof(TEvent).FullName}，当前订阅数 {SubscriberCount<TEvent>()}。");
        return new SubscriptionHandle(this, subscription);
    }

    public void Publish<TEvent>(TEvent message)
    {
        if (!_subscriptions.TryGetValue(typeof(TEvent), out var list))
        {
            return;
        }

        Subscription[] snapshot;
        lock (_gate)
        {
            snapshot = list.ToArray();
        }

        _logger.Trace($"发布事件 {typeof(TEvent).FullName}，订阅者 {snapshot.Length} 个。");
        foreach (var subscription in snapshot)
        {
            try
            {
                subscription.Handler(message);
            }
            catch (Exception ex)
            {
                // 单个订阅者失败不能影响其他订阅者，但必须留下诊断信息。
                _logger.Error($"事件 {typeof(TEvent).FullName} 的订阅者处理失败。", ex);
            }
        }
    }

    public int SubscriberCount<TEvent>()
    {
        if (!_subscriptions.TryGetValue(typeof(TEvent), out var list))
        {
            return 0;
        }

        lock (_gate)
        {
            return list.Count;
        }
    }

    private void Remove(Subscription subscription)
    {
        if (!_subscriptions.TryGetValue(subscription.EventType, out var list))
        {
            return;
        }

        lock (_gate)
        {
            list.Remove(subscription);
        }
    }

    private sealed record Subscription(Type EventType, Action<object?> Handler);

    private sealed class SubscriptionHandle : IDisposable
    {
        private readonly EventBus _owner;
        private readonly Subscription _subscription;
        private int _disposed;

        public SubscriptionHandle(EventBus owner, Subscription subscription)
        {
            _owner = owner;
            _subscription = subscription;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _owner.Remove(_subscription);
            }
        }
    }
}
