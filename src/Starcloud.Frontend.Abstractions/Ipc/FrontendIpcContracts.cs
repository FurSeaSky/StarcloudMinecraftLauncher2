using System.Text.Json;

namespace Starcloud.Frontend.Abstractions.Ipc;

public static class FrontendIpcProtocol
{
    public const string Version = "1";
    public const string MessageRequest = "request";
    public const string MessageResponse = "response";
    public const string MessageEvent = "event";
    public const string MessageHello = "hello";
    public const string HostSource = "ui-host";
    public const int MaxMessageBytes = 1024 * 1024;
}

public sealed record FrontendMessage(
    string Type,
    string ProtocolVersion,
    string Source,
    string? Target,
    string? CorrelationId,
    JsonElement? Payload);

public sealed record FrontendRequest(
    string Contract,
    string Operation,
    JsonElement? Payload,
    TimeSpan Timeout);

public sealed record FrontendResponse(
    bool Success,
    JsonElement? Result,
    string? Error,
    string? ErrorCode = null);

public sealed record FrontendEventMessage(
    string Id,
    string Version,
    string Source,
    DateTimeOffset Timestamp,
    JsonElement Payload);

public interface IFrontendMessageCodec
{
    byte[] Encode(FrontendMessage message);
    FrontendMessage Decode(ReadOnlySpan<byte> data);
}

public interface IFrontendChannel : IAsyncDisposable
{
    Task SendAsync(FrontendMessage message, CancellationToken cancellationToken = default);
    IAsyncEnumerable<FrontendMessage> ReadAllAsync(CancellationToken cancellationToken = default);
}

public interface IFrontendClient
{
    Task<FrontendResponse> CallAsync(FrontendRequest request, CancellationToken cancellationToken = default);
    event Action<FrontendEventMessage>? EventReceived;
}
