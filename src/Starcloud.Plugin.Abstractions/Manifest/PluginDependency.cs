namespace Starcloud.Plugin.Abstractions.Manifest;

public sealed record PluginDependency(string Id, string VersionRange = "*");
