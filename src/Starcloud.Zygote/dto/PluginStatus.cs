using Starcloud.Zygote.enums;

namespace Starcloud.Zygote.dto;

public sealed record PluginStatus(
    string PluginId,
    string? Version,
    PluginState State,
    string? Error = null,
    double ActivationMs = 0);
