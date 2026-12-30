namespace Starcloud.Plugin.Abstractions.Services;

public interface IServiceRegistry
{
    void Register<TContract>(TContract instance, string? providerId = null, int priority = 0)
        where TContract : class;

    bool Unregister<TContract>(string providerId)
        where TContract : class;

    TContract Get<TContract>(string? providerId = null)
        where TContract : class;

    bool TryGet<TContract>(out TContract? service, string? providerId = null)
        where TContract : class;

    IReadOnlyList<TContract> GetAll<TContract>()
        where TContract : class;
}
