namespace Starcloud.Zygote.enums;

public enum PluginState
{
    Discovered,
    Validated,
    Resolved,
    Registered,
    Loaded,
    Initialized,
    Started,
    Stopping,
    Stopped,
    ManifestInvalid,
    DependencyMissing,
    DependencyVersionMismatch,
    DependencyCycle,
    DependencyUnavailable,
    LoadFailed,
    InitializeFailed,
    StartFailed,
    RuntimeUnavailable,
    Crashed,
}
