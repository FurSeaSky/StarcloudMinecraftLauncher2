namespace Starcloud.Plugin.Abstractions.Ipc.dto;

public sealed record PluginEventPayload(string Topic, string? Payload = null);
