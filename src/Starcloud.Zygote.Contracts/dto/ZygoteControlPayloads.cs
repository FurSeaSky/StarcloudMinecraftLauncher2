namespace Starcloud.Zygote.Contracts.dto;

public sealed record ZygoteHelloPayload(int ProtocolVersion, int ProcessId, string? DataRoot = null);

public sealed record ZygoteShutdownPayload(bool Accepted, string? Error = null);
