using Starcloud.Kernel.KernelConsts;
using Starcloud.Kernel.Supervision;

namespace Starcloud.Kernel.KernelFeatures.KernelUpdate;

public enum UpdateActivationOutcome
{
    NoPendingUpdate,
    Activated,
    RolledBack,
}

public sealed record PendingUpdateApplyResult(
    UpdateActivationOutcome Outcome,
    string? Version,
    string? TargetDirectory,
    string? Error);

public interface IPendingUpdateApplier
{
    Task<PendingUpdateApplyResult> ApplyOnStartupAsync(CancellationToken cancellationToken = default);
}

public sealed class UpdateActivationCoordinator : IPendingUpdateApplier
{
    private readonly IPendingUpdateStore _store;
    private readonly string _targetDirectory;
    private readonly string _backupDirectory;
    private readonly Action<string>? _log;

    public UpdateActivationCoordinator(
        IPendingUpdateStore store,
        string targetDirectory,
        string backupDirectory,
        Action<string>? log = null)
    {
        _store = store;
        _targetDirectory = targetDirectory;
        _backupDirectory = backupDirectory;
        _log = log;
    }

    public Task<PendingUpdateApplyResult> ApplyOnStartupAsync(CancellationToken cancellationToken = default)
    {
        var pending = _store.ReadPending();
        if (pending is null)
        {
            return Task.FromResult(new PendingUpdateApplyResult(UpdateActivationOutcome.NoPendingUpdate, null, null, null));
        }

        try
        {
            if (Directory.Exists(_targetDirectory))
            {
                if (Directory.Exists(_backupDirectory))
                {
                    Directory.Delete(_backupDirectory, recursive: true);
                }
                Directory.Move(_targetDirectory, _backupDirectory);
            }

            _store.ActivateStaged(pending.StagingDirectory, _targetDirectory);
            _store.Clear();
            _log?.Invoke($"已激活暂存更新 {pending.Version}");
            return Task.FromResult(new PendingUpdateApplyResult(UpdateActivationOutcome.Activated, pending.Version, _targetDirectory, null));
        }
        catch (Exception ex)
        {
            _store.Rollback(_targetDirectory, _backupDirectory);
            _store.Clear();
            _log?.Invoke($"激活暂存更新失败，已回滚：{ex.Message}");
            return Task.FromResult(new PendingUpdateApplyResult(UpdateActivationOutcome.RolledBack, pending.Version, _targetDirectory, ex.Message));
        }
    }
}
