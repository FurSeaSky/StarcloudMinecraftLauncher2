namespace Starcloud.Plugin.Abstractions.Ipc.dto;

public sealed record PluginHelloPayload(
    int ProtocolVersion,
    string PluginId,
    IReadOnlyList<PluginOperationDescriptor>? Operations = null,
    string? AuthToken = null,
    string? Transport = null);