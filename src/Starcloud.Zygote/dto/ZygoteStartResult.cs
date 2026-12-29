namespace Starcloud.Zygote.dto;

public sealed record ZygoteStartResult(
    DependencyPlan Plan,
    string Report,
    IReadOnlyList<PluginStatus> Statuses,
    IReadOnlyList<PluginStatus> InvalidPlugins);
