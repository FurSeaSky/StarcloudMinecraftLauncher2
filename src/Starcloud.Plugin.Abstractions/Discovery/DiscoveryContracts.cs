using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Plugin.Abstractions.Discovery;

public sealed record DiscoveredPlugin(string ManifestPath, string Directory, PluginManifest? Manifest, string? Error)
{
    public bool Succeeded => Manifest is not null && Error is null;
}

public interface IPluginDiscovery
{
    IReadOnlyList<DiscoveredPlugin> Discover(IEnumerable<string> pluginDirectories);
}

public interface IPluginManifestReader
{
    bool TryRead(string manifestPath, out PluginManifest? manifest, out string? error);
}

public interface IPluginRegistry
{
    void Add(PluginDescriptor descriptor);
    bool Remove(string pluginId);
    bool TryGet(string pluginId, out PluginDescriptor? descriptor);
    IReadOnlyList<PluginDescriptor> All { get; }
}
