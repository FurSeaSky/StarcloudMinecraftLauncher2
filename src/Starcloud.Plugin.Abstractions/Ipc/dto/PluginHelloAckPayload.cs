namespace Starcloud.Plugin.Abstractions.Ipc.dto;

public sealed record PluginHelloAckPayload(
    int ProtocolVersion,
    bool Accepted,
    string? Error = null,
    string? SharedMemoryPath = null);