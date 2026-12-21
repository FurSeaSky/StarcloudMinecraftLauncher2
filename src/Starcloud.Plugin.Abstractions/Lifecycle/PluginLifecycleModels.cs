using Starcloud.Plugin.Abstractions.Manifest;

namespace Starcloud.Plugin.Abstractions.Lifecycle;

public enum PluginState
{
    Discovered,
    Validated,
    Resolved,
    Registered,
    Loaded,
    Initialized,
    Started,
    Running,
    Stopping,
    Stopped,
    ManifestInvalid,
    DependencyMissing,
    DependencyVersionMismatch,
    DependencyCycle,
    LoadFailed,
    InitializeFailed,
    StartFailed,
    RuntimeUnavailable,
    Crashed,
}

public sealed record PluginDescriptor(PluginManifest Manifest, string SourcePath, string RuntimeEntryPath, string Origin = "external");

public sealed record PluginStatus(PluginDescriptor Descriptor, PluginState State, string? Error = null, double ActivationMs = 0);
