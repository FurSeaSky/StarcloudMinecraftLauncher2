using Starcloud.Zygote.dto;
using Starcloud.Zygote.enums;
using Starcloud.Zygote.Manifest;

namespace Starcloud.Zygote.Resolution;

public sealed class DependencyResolver
{
    public DependencyPlan Resolve(IReadOnlyList<PluginDescriptor> plugins)
    {
        ArgumentNullException.ThrowIfNull(plugins);

        var byId = new Dictionary<string, PluginDescriptor>(StringComparer.Ordinal);
        var warnings = new List<ResolutionIssue>();
        var blocked = new List<ResolutionIssue>();
        var blockedIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var plugin in plugins.OrderBy(static p => p.Id, StringComparer.Ordinal))
        {
            if (!byId.TryAdd(plugin.Id, plugin))
            {
                warnings.Add(new ResolutionIssue(
                    plugin.Id,
                    $"发现重复的插件 id：{plugin.Id}，已忽略 {plugin.SourcePath}。",
                    PluginState.ManifestInvalid));
                continue;
            }
        }

        var states = new Dictionary<string, PluginState>(StringComparer.Ordinal);
        foreach (var plugin in byId.Values)
        {
            ValidateRequiredDependencies(plugin, byId, states, blocked, blockedIds);
        }

        foreach (var plugin in byId.Values)
        {
            if (blockedIds.Contains(plugin.Id))
            {
                continue;
            }

            CheckOptionalDependencies(plugin, byId, warnings);
        }

        var cycleMembers = DetectCycles(byId, blockedIds);
        foreach (var id in cycleMembers)
        {
            if (blockedIds.Add(id))
            {
                blocked.Add(new ResolutionIssue(id, "存在循环依赖。", PluginState.DependencyCycle));
            }
        }

        var ordered = TopologicalOrder(byId, blockedIds, blocked);

        return new DependencyPlan(ordered, blocked, warnings);
    }

    private static void ValidateRequiredDependencies(
        PluginDescriptor plugin,
        IReadOnlyDictionary<string, PluginDescriptor> byId,
        Dictionary<string, PluginState> states,
        List<ResolutionIssue> blocked,
        HashSet<string> blockedIds)
    {
        if (blockedIds.Contains(plugin.Id))
        {
            return;
        }

        if (states.TryGetValue(plugin.Id, out var state) && state == PluginState.Resolved)
        {
            return;
        }

        states[plugin.Id] = PluginState.Resolved;
        foreach (var dependency in plugin.Manifest.RequiredDependencies)
        {
            if (!byId.TryGetValue(dependency.Id, out var target))
            {
                Block(plugin.Id, $"缺少依赖 {dependency.Id} {dependency.VersionRange}。", PluginState.DependencyMissing, blocked, blockedIds);
                continue;
            }

            if (!VersionRangeSpec.TryParse(dependency.VersionRange, out var range) ||
                !VersionRangeSpec.TryParseVersion(target.Manifest.Version, out var version) ||
                !range.Satisfies(version))
            {
                Block(
                    plugin.Id,
                    $"依赖 {dependency.Id} 版本 {target.Manifest.Version} 不满足 {dependency.VersionRange}。",
                    PluginState.DependencyVersionMismatch,
                    blocked,
                    blockedIds);
            }
            else
            {
                ValidateRequiredDependencies(target, byId, states, blocked, blockedIds);
            }

            if (blockedIds.Contains(plugin.Id) || blockedIds.Contains(dependency.Id))
            {
                Block(plugin.Id, $"依赖 {dependency.Id} 不可用。", PluginState.DependencyUnavailable, blocked, blockedIds);
            }
        }

        states[plugin.Id] = PluginState.Resolved;
    }

    private static void CheckOptionalDependencies(
        PluginDescriptor plugin,
        IReadOnlyDictionary<string, PluginDescriptor> byId,
        List<ResolutionIssue> warnings)
    {
        foreach (var dependency in plugin.Manifest.OptionalDependencies)
        {
            if (!byId.TryGetValue(dependency.Id, out var target))
            {
                warnings.Add(new ResolutionIssue(
                    plugin.Id,
                    $"可选依赖 {dependency.Id} 未启用。",
                    PluginState.DependencyMissing));
                continue;
            }

            if (!VersionRangeSpec.TryParse(dependency.VersionRange, out var range) ||
                !VersionRangeSpec.TryParseVersion(target.Manifest.Version, out var version) ||
                !range.Satisfies(version))
            {
                warnings.Add(new ResolutionIssue(
                    plugin.Id,
                    $"可选依赖 {dependency.Id} 版本 {target.Manifest.Version} 不满足 {dependency.VersionRange}。",
                    PluginState.DependencyVersionMismatch));
            }
        }
    }

    private static HashSet<string> DetectCycles(
        IReadOnlyDictionary<string, PluginDescriptor> byId,
        HashSet<string> initiallyBlocked)
    {
        var color = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new List<string>();
        var cycle = new HashSet<string>(StringComparer.Ordinal);

        void Visit(string id)
        {
            if (initiallyBlocked.Contains(id))
            {
                return;
            }

            color.TryGetValue(id, out var c);
            if (c == 1)
            {
                var start = stack.IndexOf(id);
                for (var i = start; i >= 0 && i < stack.Count; i++)
                {
                    cycle.Add(stack[i]);
                }

                return;
            }

            if (c == 2)
            {
                return;
            }

            color[id] = 1;
            stack.Add(id);
            foreach (var dependency in byId[id].Manifest.RequiredDependencies)
            {
                if (byId.ContainsKey(dependency.Id))
                {
                    Visit(dependency.Id);
                }
            }

            stack.RemoveAt(stack.Count - 1);
            color[id] = 2;
        }

        foreach (var id in byId.Keys.OrderBy(static x => x, StringComparer.Ordinal))
        {
            Visit(id);
        }

        return cycle;
    }

    private static IReadOnlyList<PluginDescriptor> TopologicalOrder(
        IReadOnlyDictionary<string, PluginDescriptor> byId,
        HashSet<string> blockedIds,
        List<ResolutionIssue> blocked)
    {
        var result = new List<PluginDescriptor>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var visiting = new HashSet<string>(StringComparer.Ordinal);

        void Visit(string id)
        {
            if (blockedIds.Contains(id) || !visited.Add(id))
            {
                return;
            }

            if (!visiting.Add(id))
            {
                return;
            }

            foreach (var dependency in byId[id].Manifest.RequiredDependencies)
            {
                if (byId.ContainsKey(dependency.Id) && !blockedIds.Contains(dependency.Id))
                {
                    if (visiting.Contains(dependency.Id))
                    {
                        var issue = new ResolutionIssue(id, "存在循环依赖。", PluginState.DependencyCycle);
                        if (!blocked.Any(b => b.PluginId == id && b.State == PluginState.DependencyCycle))
                        {
                            blocked.Add(issue);
                        }
                    }

                    Visit(dependency.Id);
                }
            }

            visiting.Remove(id);
            if (!blockedIds.Contains(id))
            {
                result.Add(byId[id]);
            }
        }

        foreach (var id in byId.Keys.OrderBy(static x => x, StringComparer.Ordinal))
        {
            Visit(id);
        }

        return result;
    }

    private static void Block(
        string pluginId,
        string reason,
        PluginState state,
        List<ResolutionIssue> blocked,
        HashSet<string> blockedIds)
    {
        if (!blockedIds.Add(pluginId))
        {
            return;
        }

        blocked.Add(new ResolutionIssue(pluginId, reason, state));
    }
}
