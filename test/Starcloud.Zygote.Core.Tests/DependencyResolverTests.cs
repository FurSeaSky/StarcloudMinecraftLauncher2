using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.enums;
using Starcloud.Zygote.Resolution;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class DependencyResolverTests
{
    private static PluginDescriptor Descriptor(
        string id,
        string version = "1.0.0",
        IReadOnlyList<PluginDependency>? required = null,
        IReadOnlyList<PluginDependency>? optional = null) =>
        new(
            new PluginManifest
            {
                Id = id,
                Name = id,
                Version = version,
                RuntimeEntry = id + ".dll",
                RequiredDependencies = required ?? Array.Empty<PluginDependency>(),
                OptionalDependencies = optional ?? Array.Empty<PluginDependency>(),
            },
            "/plugins/" + id,
            "/plugins/" + id + "/" + id + ".dll");

    [Fact]
    public void Resolve_OrdersDependenciesBeforeDependents()
    {
        var plan = new DependencyResolver().Resolve(new[]
        {
            Descriptor("app", required: new[] { new PluginDependency("base", ">=1.0.0") }),
            Descriptor("base"),
        });

        Assert.Empty(plan.Blocked);
        Assert.Equal(new[] { "base", "app" }, plan.Order.Select(d => d.Id));
    }

    [Fact]
    public void Resolve_BlocksMissingRequiredAndReportsWarningsForOptional()
    {
        var plan = new DependencyResolver().Resolve(new[]
        {
            Descriptor("app", required: new[] { new PluginDependency("missing") }),
            Descriptor("healthy", optional: new[] { new PluginDependency("optional-missing") }),
        });

        Assert.Equal(new[] { "healthy" }, plan.Order.Select(d => d.Id));
        Assert.Single(plan.Blocked);
        Assert.Equal(PluginState.DependencyMissing, plan.Blocked[0].State);
        Assert.Single(plan.Warnings);
    }

    [Fact]
    public void Resolve_DetectsCycles()
    {
        var plan = new DependencyResolver().Resolve(new[]
        {
            Descriptor("a", required: new[] { new PluginDependency("b") }),
            Descriptor("b", required: new[] { new PluginDependency("a") }),
        });

        Assert.Empty(plan.Order);
        Assert.Contains(plan.Blocked, i => i.State == PluginState.DependencyCycle);
    }
}
