namespace Starcloud.Plugin.Abstractions.Events;

public interface IEventBus
{
    IDisposable Subscribe<TEvent>(Action<TEvent> handler);

    void Publish<TEvent>(TEvent message);

    int SubscriberCount<TEvent>();
}
