namespace Starcloud.Zygote.dto;


public sealed record DependencyPlan(
    IReadOnlyList<PluginDescriptor> Order,
    IReadOnlyList<ResolutionIssue> Blocked,
    IReadOnlyList<ResolutionIssue> Warnings)
{
    public static DependencyPlan Empty { get; } =
        new(Array.Empty<PluginDescriptor>(), Array.Empty<ResolutionIssue>(), Array.Empty<ResolutionIssue>());
}
