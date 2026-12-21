using System.Text.Json;

namespace Starcloud.Plugin.Abstractions.Communication;

public sealed record EventEnvelope(
    string Id,
    string Version,
    string SourcePluginId,
    DateTimeOffset Timestamp,
    JsonElement Payload);

public sealed record ServiceCallRequest(
    string Contract,
    string Operation,
    string? CallerPluginId,
    JsonElement? Payload,
    TimeSpan Timeout);

public sealed record ServiceCallResponse(bool Success, JsonElement? Result, string? Error, string? ErrorCode = null);

public interface IServiceCallDispatcher
{
    Task<ServiceCallResponse> DispatchAsync(ServiceCallRequest request, CancellationToken cancellationToken = default);
}

public interface IServiceCaller
{
    Task<ServiceCallResponse> CallAsync(ServiceCallRequest request, CancellationToken cancellationToken = default);
}

public interface ICommunicationHub : IServiceCaller
{
    IServiceCallDispatcher Dispatcher { get; }
    IReadOnlyList<RegisteredServiceOperation> Operations { get; }
    void RegisterOperation(RegisteredServiceOperation operation);
    void UnregisterByPlugin(string pluginId);
}

public sealed record RegisteredServiceOperation(
    string PluginId,
    string Contract,
    string Operation,
    Func<JsonElement?, CancellationToken, Task<JsonElement?>> Handler);

public sealed record IpcMessage(
    string Type,
    string ProtocolVersion,
    string Source,
    string? Target,
    string? CorrelationId,
    JsonElement? Payload);

public interface IIpcMessageCodec
{
    byte[] Encode(IpcMessage message);
    IpcMessage Decode(ReadOnlySpan<byte> data);
}

public interface IIpcChannel : IAsyncDisposable
{
    Task SendAsync(IpcMessage message, CancellationToken cancellationToken = default);
    IAsyncEnumerable<IpcMessage> ReadAllAsync(CancellationToken cancellationToken = default);
}

public interface IIpcTransport
{
    Task<IIpcChannel> ConnectAsync(string endpoint, CancellationToken cancellationToken = default);
}

public sealed record IpcLimits(int MaxMessageBytes = 1024 * 1024, string CurrentProtocolVersion = "1")
{
    public static readonly IpcLimits Default = new();
}
