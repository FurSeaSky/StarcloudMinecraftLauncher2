using Starcloud.Plugin.Abstractions.Ipc;
using Starcloud.Plugin.Abstractions.Ipc.dto;

namespace Starcloud.Plugin.Abstractions.Communication;

public interface IPluginCommunication
{
    void RegisterOperation(string contract, string operation, Func<string?, CancellationToken, Task<string?>> handler);

    void RegisterOperation(
        string contract,
        string operation,
        Func<string?, CancellationToken, Task<string?>> handler,
        bool idempotent);

    Task<PluginServiceCallResult> CallAsync(
        string contract,
        string operation,
        string? payload = null,
        CancellationToken cancellationToken = default);

    Task<PluginServiceCallResult> CallAsync(
        string contract,
        string operation,
        string? payload,
        bool retryOnReconnect,
        CancellationToken cancellationToken = default);

    IDisposable Subscribe(string topic, Action<string?> handler);

    void Publish(string topic, string? payload = null);
}
