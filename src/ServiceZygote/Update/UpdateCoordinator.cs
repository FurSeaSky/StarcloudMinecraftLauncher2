using Starcloud.Plugin.Abstractions.Update;

namespace ServiceZygote.Update;

public sealed class UpdateCoordinator : IUpdateCoordinator
{
    private readonly Dictionary<string, PluginDesiredState> _desired = new(StringComparer.Ordinal);

    public IReadOnlyList<PluginDesiredState> Desired => _desired.Values.ToArray();

    public void SetDesired(PluginDesiredState desired)
    {
        ArgumentNullException.ThrowIfNull(desired);
        _desired[desired.PluginId] = desired;
    }

    public IReadOnlyList<PluginStateChange> CompareActual(IEnumerable<PluginActualState> actual)
    {
        ArgumentNullException.ThrowIfNull(actual);
        var actualById = actual.ToDictionary(a => a.PluginId, StringComparer.Ordinal);
        var changes = new List<PluginStateChange>();

        foreach (var desired in _desired.Values.OrderBy(d => d.PluginId, StringComparer.Ordinal))
        {
            if (!actualById.TryGetValue(desired.PluginId, out var current))
            {
                changes.Add(new PluginStateChange(desired.PluginId, desired, null));
                continue;
            }

            var versionMismatch = desired.Version is not null && !string.Equals(desired.Version, current.Version, StringComparison.Ordinal);
            if (!desired.Enabled || !current.Running || versionMismatch)
            {
                changes.Add(new PluginStateChange(desired.PluginId, desired, current));
            }
        }

        foreach (var state in actualById.Values.OrderBy(a => a.PluginId, StringComparer.Ordinal))
        {
            if (!_desired.ContainsKey(state.PluginId))
            {
                changes.Add(new PluginStateChange(state.PluginId, null, state));
            }
        }

        return changes;
    }

    public PluginUpdateCommit CommitPending(string pluginId, string targetDirectory, string stagingDirectory, string? previousVersion = null)
    {
        if (!Directory.Exists(stagingDirectory))
        {
            throw new DirectoryNotFoundException($"待提交目录不存在：{stagingDirectory}");
        }

        string? backupDirectory = null;
        if (Directory.Exists(targetDirectory))
        {
            backupDirectory = targetDirectory.TrimEnd(Path.DirectorySeparatorChar) + ".backup-" + Guid.NewGuid().ToString("N");
            Directory.Move(targetDirectory, backupDirectory);
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(targetDirectory))!);
            Directory.Move(stagingDirectory, targetDirectory);
        }
        catch
        {
            if (backupDirectory is not null && !Directory.Exists(targetDirectory))
            {
                Directory.Move(backupDirectory, targetDirectory);
            }
            throw;
        }

        return new PluginUpdateCommit(pluginId, targetDirectory, backupDirectory, previousVersion);
    }

    public void RollbackPending(PluginUpdateCommit commit)
    {
        ArgumentNullException.ThrowIfNull(commit);
        if (commit.BackupDirectory is not null && Directory.Exists(commit.BackupDirectory))
        {
            if (Directory.Exists(commit.TargetDirectory))
            {
                var discard = commit.TargetDirectory.TrimEnd(Path.DirectorySeparatorChar) + ".discard-" + Guid.NewGuid().ToString("N");
                Directory.Move(commit.TargetDirectory, discard);
                Directory.Move(commit.BackupDirectory, commit.TargetDirectory);
                Directory.Delete(discard, recursive: true);
            }
            else
            {
                Directory.Move(commit.BackupDirectory, commit.TargetDirectory);
            }
        }
        else if (Directory.Exists(commit.TargetDirectory))
        {
            Directory.Delete(commit.TargetDirectory, recursive: true);
        }
    }
}
