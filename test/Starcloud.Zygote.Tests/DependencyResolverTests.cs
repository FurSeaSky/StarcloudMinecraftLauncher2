using ServiceZygote.Resolution;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Zygote.Tests;

public sealed class DependencyResolverTests
{
    private readonly DependencyResolver _resolver = new();

    private static PluginDescriptor Plugin(string id, string version = "1.0.0", PluginManifest? manifest = null) => new(
        manifest ?? new PluginManifest
        {
            Id = id,
            Name = id,
            Version = version,
            RuntimeType = PluginRuntimeType.DotNet,
            RuntimeEntry = id + ".dll",
        },
        "/plugins/" + id,
        "/plugins/" + id + "/" + id + ".dll");

    private static PluginDescriptor WithDeps(string id, string version, (string Id, string Range)[] required, (string Id, string Range)[]? optional = null) => Plugin(id, version, new PluginManifest
    {
        Id = id,
        Name = id,
        Version = version,
        RuntimeType = PluginRuntimeType.DotNet,
        RuntimeEntry = id + ".dll",
        RequiredDependencies = required.Select(r => new PluginDependency(r.Id, r.Range)).ToArray(),
        OptionalDependencies = (optional ?? []).Select(r => new PluginDependency(r.Id, r.Range)).ToArray(),
    });

    [Fact]
    public void OrdersDependenciesBeforeDependents()
    {
        var plan = _resolver.Resolve([WithDeps("app", "1.0.0", [("core", "^1.0.0")]), Plugin("core", "1.0.0")]);
        Assert.Empty(plan.Blocked);
        Assert.Equal(["core", "app"], plan.Order.Select(p => p.Manifest.Id));
    }

    [Fact]
    public void DeterministicOrderIndependentOfInputOrder()
    {
        var a = Plugin("a");
        var b = WithDeps("b", "1.0.0", [("a", "*")]);
        var c = Plugin("c");
        var plan1 = _resolver.Resolve([c, b, a]);
        var plan2 = _resolver.Resolve([a, b, c]);
        Assert.Equal(plan1.Order.Select(p => p.Manifest.Id), plan2.Order.Select(p => p.Manifest.Id));
    }

    [Fact]
    public void BlocksMissingRequiredDependency()
    {
        var plan = _resolver.Resolve([WithDeps("app", "1.0.0", [("core", "^1.0.0")])]);
        Assert.Empty(plan.Order);
        var issue = Assert.Single(plan.Blocked);
        Assert.Equal("app", issue.PluginId);
        Assert.Equal(PluginState.DependencyMissing, issue.State);
        Assert.Contains("core", issue.Reason);
        Assert.Contains("缺少依赖", issue.Reason);
    }

    [Fact]
    public void BlocksVersionMismatch()
    {
        var plan = _resolver.Resolve([WithDeps("app", "1.0.0", [("core", "^2.0.0")]), Plugin("core", "1.0.0")]);
        Assert.Equal(["core"], plan.Order.Select(p => p.Manifest.Id));
        var issue = Assert.Single(plan.Blocked, i => i.PluginId == "app");
        Assert.Equal(PluginState.DependencyVersionMismatch, issue.State);
        Assert.Contains("版本", issue.Reason);
        Assert.Contains("不满足", issue.Reason);
    }

    [Fact]
    public void PropagatesBlockedToTransitiveDependents()
    {
        var plan = _resolver.Resolve([
            WithDeps("app", "1.0.0", [("mid", "*")]),
            WithDeps("mid", "1.0.0", [("core", "^9.0.0")]),
            Plugin("core", "1.0.0"),
        ]);
        Assert.Equal(["core"], plan.Order.Select(p => p.Manifest.Id));
        Assert.Contains(plan.Blocked, i => i.PluginId == "mid" && i.State == PluginState.DependencyVersionMismatch);
        Assert.Contains(plan.Blocked, i => i.PluginId == "app" && i.Reason.Contains("mid"));
    }

    [Fact]
    public void DetectsCyclesAndReportsState()
    {
        var plan = _resolver.Resolve([
            WithDeps("a", "1.0.0", [("b", "*")]),
            WithDeps("b", "1.0.0", [("a", "*")]),
            Plugin("ok"),
        ]);
        Assert.Equal(["ok"], plan.Order.Select(p => p.Manifest.Id));
        Assert.Equal(2, plan.Blocked.Count(i => i.State == PluginState.DependencyCycle));
        Assert.Contains("循环依赖", plan.Blocked.First(i => i.PluginId == "a").Reason);
    }

    [Fact]
    public void OptionalMissingProducesWarningButStarts()
    {
        var plan = _resolver.Resolve([WithDeps("app", "1.0.0", [], [("extra", "^1.0.0")])]);
        Assert.Single(plan.Order);
        Assert.Empty(plan.Blocked);
        var warning = Assert.Single(plan.Warnings);
        Assert.Equal("app", warning.PluginId);
        Assert.Contains("可选", warning.Reason);
        Assert.Contains("extra", warning.Reason);
    }

    [Fact]
    public void OptionalPresentAddsOrderingEdge()
    {
        var plan = _resolver.Resolve([
            WithDeps("app", "1.0.0", [], [("extra", "^1.0.0")]),
            Plugin("extra", "1.0.0"),
        ]);
        Assert.Equal(["extra", "app"], plan.Order.Select(p => p.Manifest.Id));
        Assert.Empty(plan.Warnings);
    }

    [Fact]
    public void OptionalVersionMismatchIsWarningNotBlock()
    {
        var plan = _resolver.Resolve([
            WithDeps("app", "1.0.0", [], [("extra", "^2.0.0")]),
            Plugin("extra", "1.0.0"),
        ]);
        Assert.Equal(["app", "extra"], plan.Order.Select(p => p.Manifest.Id));
        Assert.Single(plan.Warnings);
        Assert.Empty(plan.Blocked);
    }

    [Fact]
    public void DiamondDependencyResolvedOnce()
    {
        var plan = _resolver.Resolve([
            WithDeps("top", "1.0.0", [("left", "*"), ("right", "*")]),
            WithDeps("left", "1.0.0", [("base", "*")]),
            WithDeps("right", "1.0.0", [("base", "*")]),
            Plugin("base"),
        ]);
        Assert.Empty(plan.Blocked);
        Assert.Equal(4, plan.Order.Count);
        var ids = plan.Order.Select(p => p.Manifest.Id).ToList();
        Assert.True(ids.IndexOf("base") < ids.IndexOf("left"));
        Assert.True(ids.IndexOf("base") < ids.IndexOf("right"));
        Assert.Equal("top", ids[^1]);
    }
}
