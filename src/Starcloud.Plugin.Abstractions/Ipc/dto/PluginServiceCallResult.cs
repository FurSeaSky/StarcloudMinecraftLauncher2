namespace Starcloud.Plugin.Abstractions.Ipc.dto;

public sealed record PluginServiceCallResult(
    bool Success,
    string? Result = null,
    string? Error = null,
    string? ErrorCode = null);
