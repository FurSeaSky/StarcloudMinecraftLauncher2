using ServiceZygote.Discovery;
using ServiceZygote.Manifest;
using ServiceZygote.Registry;
using Starcloud.Plugin.Abstractions.Discovery;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Zygote.Tests;

public sealed class PluginDiscoveryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "starcloud-zygote-tests", Guid.NewGuid().ToString("N"));

    public PluginDiscoveryTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private string WritePlugin(string relativeDir, string json)
    {
        var dir = Path.Combine(_root, relativeDir);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "plugin.json"), json);
        return dir;
    }

    [Fact]
    public void Reader_ParsesFullManifest()
    {
        var dir = WritePlugin("alpha", """
        {
          "id": "sample.alpha",
          "name": "示例插件",
          "version": "1.2.3",
          "apiVersion": "1",
          "description": "desc",
          "runtime": { "type": "dotnet", "entry": "Sample.Alpha.dll" },
          "dependencies": {
            "required": [ { "id": "core.base", "versionRange": "^1.0.0" } ],
            "optional": [ { "id": "ui.extra" } ]
          },
          "permissions": [ "launcher:events" ]
        }
        """);
        var reader = new PluginManifestReader();
        var ok = reader.TryRead(Path.Combine(dir, "plugin.json"), out var manifest, out var error);
        Assert.True(ok, error);
        Assert.NotNull(manifest);
        Assert.Equal("sample.alpha", manifest!.Id);
        Assert.Equal("示例插件", manifest.Name);
        Assert.Equal("1.2.3", manifest.Version);
        Assert.Equal(PluginRuntimeType.DotNet, manifest.RuntimeType);
        Assert.Equal("Sample.Alpha.dll", manifest.RuntimeEntry);
        var req = Assert.Single(manifest.RequiredDependencies);
        Assert.Equal("core.base", req.Id);
        Assert.Equal("^1.0.0", req.VersionRange);
        var opt = Assert.Single(manifest.OptionalDependencies);
        Assert.Equal("ui.extra", opt.Id);
        Assert.Equal("*", opt.VersionRange);
        Assert.Equal(["launcher:events"], manifest.Permissions);
    }

    [Theory]
    [InlineData("javascript", PluginRuntimeType.JavaScript)]
    [InlineData("python", PluginRuntimeType.Python)]
    [InlineData("frontend", PluginRuntimeType.Frontend)]
    [InlineData("dotnet", PluginRuntimeType.DotNet)]
    public void Reader_MapsRuntimeTypes(string type, PluginRuntimeType expected)
    {
        var dir = WritePlugin("rt-" + type, $$"""
        { "id": "sample.rt", "name": "rt", "version": "1.0.0", "runtime": { "type": "{{type}}", "entry": "entry" } }
        """);
        Assert.True(new PluginManifestReader().TryRead(Path.Combine(dir, "plugin.json"), out var manifest, out _));
        Assert.Equal(expected, manifest!.RuntimeType);
    }

    [Fact]
    public void Reader_ReportsInvalidJson()
    {
        var dir = WritePlugin("bad", "{ not json");
        var ok = new PluginManifestReader().TryRead(Path.Combine(dir, "plugin.json"), out var manifest, out var error);
        Assert.False(ok);
        Assert.Null(manifest);
        Assert.Contains("JSON", error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Reader_ReportsMissingFile()
    {
        var ok = new PluginManifestReader().TryRead(Path.Combine(_root, "nope.json"), out var manifest, out var error);
        Assert.False(ok);
        Assert.Null(manifest);
        Assert.Contains("不存在", error!);
    }

    [Fact]
    public void Discovery_ScansSubdirectoriesAndCollectsErrors()
    {
        WritePlugin("alpha", """{ "id": "a", "name": "A", "version": "1.0.0", "runtime": { "type": "dotnet", "entry": "a.dll" } }""");
        WritePlugin("beta", "{ broken");
        Directory.CreateDirectory(Path.Combine(_root, "empty"));

        var discovered = new PluginDiscovery(new PluginManifestReader()).Discover([_root]);
        Assert.Equal(2, discovered.Count);
        Assert.Single(discovered, d => d.Succeeded && d.Manifest!.Id == "a");
        var failed = Assert.Single(discovered, d => !d.Succeeded);
        Assert.Contains("beta", failed.ManifestPath);
        Assert.NotNull(failed.Error);
    }

    [Fact]
    public void Discovery_IgnoresMissingDirectory()
    {
        var discovered = new PluginDiscovery(new PluginManifestReader()).Discover([Path.Combine(_root, "missing")]);
        Assert.Empty(discovered);
    }

    [Fact]
    public void Validator_AcceptsValidManifestAndReportsAllIssues()
    {
        var valid = new PluginManifest
        {
            Id = "sample.alpha",
            Name = "Alpha",
            Version = "1.0.0",
            RuntimeType = PluginRuntimeType.DotNet,
            RuntimeEntry = "a.dll",
            RequiredDependencies = [new PluginDependency("core.base", "^1.0.0")],
            OptionalDependencies = [new PluginDependency("extra", "*")],
        };
        var validator = new ManifestValidator();
        Assert.Empty(validator.Validate(valid));

        var invalid = new PluginManifest
        {
            Id = "Bad Id!",
            Name = "",
            Version = "not-a-version",
            ApiVersion = "9",
            RuntimeType = PluginRuntimeType.DotNet,
            RuntimeEntry = "",
            RequiredDependencies = [new PluginDependency("", "1.0.0"), new PluginDependency("dup", "1.0.0"), new PluginDependency("dup", "1.0.0")],
            OptionalDependencies = [new PluginDependency("opt", ">>bad")],
        };
        var issues = validator.Validate(invalid);
        var fields = issues.Select(i => i.Field).ToHashSet();
        Assert.Contains("id", fields);
        Assert.Contains("name", fields);
        Assert.Contains("version", fields);
        Assert.Contains("apiVersion", fields);
        Assert.Contains("runtime.entry", fields);
        Assert.Contains("dependencies.required", fields);
        Assert.Contains("dependencies.optional", fields);
        Assert.Contains(issues, i => i.Field == "dependencies.required" && i.Message.Contains("重复", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_HandlesNullManifest()
    {
        Assert.NotEmpty(new ManifestValidator().Validate(null!));
    }

    [Fact]
    public void Registry_AddsRemovesAndRejectsDuplicates()
    {
        var registry = new PluginRegistry();
        var d1 = Descriptor("a");
        registry.Add(d1);
        Assert.True(registry.TryGet("a", out var found));
        Assert.Same(d1, found);
        Assert.Single(registry.All);
        Assert.Throws<InvalidOperationException>(() => registry.Add(Descriptor("a")));
        Assert.True(registry.Remove("a"));
        Assert.False(registry.Remove("a"));
        Assert.Empty(registry.All);
    }

    private static PluginDescriptor Descriptor(string id) => new(
        new PluginManifest
        {
            Id = id,
            Name = id,
            Version = "1.0.0",
            RuntimeType = PluginRuntimeType.DotNet,
            RuntimeEntry = id + ".dll",
        },
        "/plugins/" + id,
        "/plugins/" + id + "/" + id + ".dll");
}
