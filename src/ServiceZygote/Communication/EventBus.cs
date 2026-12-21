using System.Collections.Concurrent;
using Starcloud.Plugin.Abstractions.Lifecycle;

namespace ServiceZygote.Communication;

public sealed class EventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, List<Subscription>> _subscriptions = new();

    public void Publish<TEvent>(TEvent payload) where TEvent : notnull
    {
        if (!_subscriptions.TryGetValue(typeof(TEvent), out var list))
        {
            return;
        }

        Subscription[] snapshot;
        lock (list)
        {
            snapshot = list.ToArray();
        }
        foreach (var subscription in snapshot)
        {
            if (subscription.IsDisposed)
            {
                continue;
            }
            try
            {
                ((Action<TEvent>)subscription.Handler)(payload);
            }
            catch
            {
                // 单个订阅者异常不能中断其它订阅者
            }
        }
    }

    public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : notnull
    {
        ArgumentNullException.ThrowIfNull(handler);
        var list = _subscriptions.GetOrAdd(typeof(TEvent), _ => []);
        var subscription = new Subscription(() =>
        {
            lock (list)
            {
                var index = list.FindIndex(s => s.IsDisposed);
                while (index >= 0)
                {
                    list.RemoveAt(index);
                    index = list.FindIndex(s => s.IsDisposed);
                }
            }
        }, handler);
        lock (list)
        {
            list.Add(subscription);
        }
        return subscription;
    }

    public int SubscriberCount<TEvent>() where TEvent : notnull
    {
        if (!_subscriptions.TryGetValue(typeof(TEvent), out var list))
        {
            return 0;
        }
        lock (list)
        {
            return list.Count;
        }
    }

    private sealed class Subscription(Action onDispose, Delegate handler) : IDisposable
    {
        private bool _disposed;

        public Delegate Handler { get; } = handler;
        public bool IsDisposed => _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            onDispose();
        }
    }
}
