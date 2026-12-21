using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Resolution;

namespace ServiceZygote.Resolution;

public sealed class DependencyResolver : IDependencyResolver
{
    public DependencyPlan Resolve(IReadOnlyList<PluginDescriptor> plugins)
    {
        if (plugins is null || plugins.Count == 0)
        {
            return DependencyPlan.Empty;
        }

        var order = new List<PluginDescriptor>();
        var blocked = new List<ResolutionIssue>();
        var warnings = new List<ResolutionIssue>();
        var byId = new Dictionary<string, PluginDescriptor>(StringComparer.Ordinal);

        foreach (var descriptor in plugins)
        {
            var id = descriptor.Manifest.Id;
            if (!byId.TryAdd(id, descriptor))
            {
                warnings.Add(new ResolutionIssue(id, $"插件 id 重复，已忽略后登记的插件：{id}", PluginState.DependencyMissing));
            }
        }

        var edges = byId.Keys.ToDictionary(k => k, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var descriptor in byId.Values)
        {
            var id = descriptor.Manifest.Id;
            foreach (var dependency in descriptor.Manifest.RequiredDependencies ?? [])
            {
                ResolveRequired(descriptor, dependency, byId, edges, blocked);
            }
            foreach (var dependency in descriptor.Manifest.OptionalDependencies ?? [])
            {
                ResolveOptional(descriptor, dependency, byId, edges, warnings);
            }
        }

        var blockedIds = blocked.Select(b => b.PluginId).ToHashSet(StringComparer.Ordinal);
        foreach (var descriptor in byId.Values)
        {
            var id = descriptor.Manifest.Id;
            if (blockedIds.Contains(id))
            {
                continue;
            }
            var blockedDependency = edges[id].FirstOrDefault(blockedIds.Contains);
            if (blockedDependency is not null)
            {
                blocked.Add(new ResolutionIssue(id, $"依赖 {blockedDependency} 不可用", PluginState.DependencyMissing));
                blockedIds.Add(id);
            }
        }

        var state = new Dictionary<string, VisitState>(StringComparer.Ordinal);
        foreach (var id in byId.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (!blockedIds.Contains(id))
            {
                Visit(id, edges, byId, state, order, blocked, blockedIds);
            }
        }

        return new DependencyPlan(order, blocked, warnings);
    }

    private static void ResolveRequired(
        PluginDescriptor descriptor,
        PluginDependency dependency,
        Dictionary<string, PluginDescriptor> byId,
        Dictionary<string, List<string>> edges,
        List<ResolutionIssue> blocked)
    {
        var id = descriptor.Manifest.Id;
        if (!byId.TryGetValue(dependency.Id, out var provider))
        {
            blocked.Add(new ResolutionIssue(id, $"缺少依赖 {dependency.Id} {dependency.VersionRange}", PluginState.DependencyMissing));
            return;
        }
        if (!VersionRange.Satisfies(provider.Manifest.Version, dependency.VersionRange))
        {
            blocked.Add(new ResolutionIssue(
                id,
                $"依赖 {dependency.Id} 版本 {provider.Manifest.Version} 不满足 {dependency.VersionRange}",
                PluginState.DependencyVersionMismatch));
            return;
        }
        AddEdge(edges, id, dependency.Id);
    }

    private static void ResolveOptional(
        PluginDescriptor descriptor,
        PluginDependency dependency,
        Dictionary<string, PluginDescriptor> byId,
        Dictionary<string, List<string>> edges,
        List<ResolutionIssue> warnings)
    {
        var id = descriptor.Manifest.Id;
        if (!byId.TryGetValue(dependency.Id, out var provider))
        {
            warnings.Add(new ResolutionIssue(id, $"可选依赖 {dependency.Id} {dependency.VersionRange} 未启用：未找到插件", PluginState.DependencyMissing));
            return;
        }
        if (!VersionRange.Satisfies(provider.Manifest.Version, dependency.VersionRange))
        {
            warnings.Add(new ResolutionIssue(
                id,
                $"可选依赖 {dependency.Id} {dependency.VersionRange} 未启用：当前版本 {provider.Manifest.Version} 不满足",
                PluginState.DependencyVersionMismatch));
            return;
        }
        AddEdge(edges, id, dependency.Id);
    }

    private static void AddEdge(Dictionary<string, List<string>> edges, string from, string to)
    {
        if (!edges[from].Contains(to, StringComparer.Ordinal))
        {
            edges[from].Add(to);
        }
    }

    private static bool Visit(
        string id,
        Dictionary<string, List<string>> edges,
        Dictionary<string, PluginDescriptor> byId,
        Dictionary<string, VisitState> state,
        List<PluginDescriptor> order,
        List<ResolutionIssue> blocked,
        HashSet<string> blockedIds)
    {
        if (state.TryGetValue(id, out var current))
        {
            return current == VisitState.Done;
        }

        state[id] = VisitState.Visiting;
        foreach (var dependency in edges[id].OrderBy(d => d, StringComparer.Ordinal))
        {
            if (blockedIds.Contains(dependency))
            {
                Block(id, $"依赖 {dependency} 不可用", PluginState.DependencyMissing, blocked, blockedIds, state);
                return false;
            }

            if (state.TryGetValue(dependency, out var depState) && depState == VisitState.Visiting)
            {
                Block(dependency, "存在循环依赖", PluginState.DependencyCycle, blocked, blockedIds, state);
                Block(id, "存在循环依赖", PluginState.DependencyCycle, blocked, blockedIds, state);
                return false;
            }

            if (!Visit(dependency, edges, byId, state, order, blocked, blockedIds))
            {
                Block(id, $"依赖 {dependency} 不可用", PluginState.DependencyMissing, blocked, blockedIds, state);
                return false;
            }
        }

        state[id] = VisitState.Done;
        order.Add(byId[id]);
        return true;
    }

    private static void Block(
        string id,
        string reason,
        PluginState stateValue,
        List<ResolutionIssue> blocked,
        HashSet<string> blockedIds,
        Dictionary<string, VisitState> state)
    {
        if (blockedIds.Add(id))
        {
            blocked.Add(new ResolutionIssue(id, reason, stateValue));
        }
        state[id] = VisitState.Blocked;
    }

    private enum VisitState
    {
        Visiting,
        Done,
        Blocked,
    }
}
