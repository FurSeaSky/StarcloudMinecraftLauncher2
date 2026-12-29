namespace Starcloud.Plugin.Abstractions.Ipc.dto;

public sealed record PluginServiceCallPayload(string Contract, string Operation, string? Payload = null);
