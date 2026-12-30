namespace Starcloud.Ipc;

public sealed record IpcEnvelope(
    int ProtocolVersion,
    string Type,
    string? CorrelationId = null,
    string? Source = null,
    string? Target = null,
    string? Payload = null);
