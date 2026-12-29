using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Zygote.dto;

public sealed record PluginManifestReadResult(
    PluginManifest? Manifest,
    IReadOnlyList<string> Errors);
