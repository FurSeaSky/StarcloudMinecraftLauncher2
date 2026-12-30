namespace Starcloud.Plugin.Abstractions.Lifecycle;

public enum PluginRuntimeState
{
    Created,
    Initialized,
    Started,
    Stopping,
    Stopped,
    Faulted,
}
