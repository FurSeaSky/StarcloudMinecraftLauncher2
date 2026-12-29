namespace Starcloud.Plugin.Abstractions.Manifest;

public sealed record PluginManifest
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
    public string ApiVersion { get; init; } = PluginApiVersion.Current;
    public string? Description { get; init; }
    public PluginRuntimeType RuntimeType { get; init; } = PluginRuntimeType.DotNet;
    public required string RuntimeEntry { get; init; }
    public IReadOnlyList<PluginDependency> RequiredDependencies { get; init; } = Array.Empty<PluginDependency>();
    public IReadOnlyList<PluginDependency> OptionalDependencies { get; init; } = Array.Empty<PluginDependency>();
    public IReadOnlyList<string> Permissions { get; init; } = Array.Empty<string>();
}
