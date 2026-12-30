using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Zygote.dto;


public sealed record PluginDescriptor(
    PluginManifest Manifest,
    string SourcePath,
    string RuntimeEntryPath,
    string Origin = "external")
{
    public string Id => Manifest.Id;
}