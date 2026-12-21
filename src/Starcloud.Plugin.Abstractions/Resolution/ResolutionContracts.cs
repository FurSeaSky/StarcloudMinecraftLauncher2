using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Plugin.Abstractions.Resolution;

public sealed record ResolutionIssue(string PluginId, string Reason, PluginState State);

public sealed record DependencyPlan(
    IReadOnlyList<PluginDescriptor> Order,
    IReadOnlyList<ResolutionIssue> Blocked,
    IReadOnlyList<ResolutionIssue> Warnings)
{
    public static readonly DependencyPlan Empty = new([], [], []);
}

public interface IDependencyResolver
{
    DependencyPlan Resolve(IReadOnlyList<PluginDescriptor> plugins);
}
