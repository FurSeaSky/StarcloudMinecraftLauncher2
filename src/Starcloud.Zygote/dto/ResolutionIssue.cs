using Starcloud.Zygote.enums;

namespace Starcloud.Zygote.dto;



public sealed record ResolutionIssue(
    string PluginId,
    string Reason,
    PluginState State);