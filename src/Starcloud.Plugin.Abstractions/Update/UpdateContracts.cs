namespace Starcloud.Plugin.Abstractions.Update;

public sealed record PluginDesiredState(string PluginId, bool Enabled, string? Version = null);

public sealed record PluginActualState(string PluginId, string Version, bool Running);

public sealed record PluginStateChange(string PluginId, PluginDesiredState? Desired, PluginActualState? Actual);

public sealed record PluginUpdateCommit(string PluginId, string TargetDirectory, string? BackupDirectory, string? PreviousVersion);

public interface IUpdateCoordinator
{
    void SetDesired(PluginDesiredState desired);
    IReadOnlyList<PluginDesiredState> Desired { get; }
    IReadOnlyList<PluginStateChange> CompareActual(IEnumerable<PluginActualState> actual);
    PluginUpdateCommit CommitPending(string pluginId, string targetDirectory, string stagingDirectory, string? previousVersion = null);
    void RollbackPending(PluginUpdateCommit commit);
}
