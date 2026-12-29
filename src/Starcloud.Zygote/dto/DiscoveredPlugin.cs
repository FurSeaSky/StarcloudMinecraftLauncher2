using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Zygote.dto;

public sealed record DiscoveredPlugin(
    string ManifestPath,
    string Directory,
    PluginManifest? Manifest,
    string? Error);
