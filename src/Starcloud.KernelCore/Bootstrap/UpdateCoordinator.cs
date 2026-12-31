using Starcloud.KernelCore.Bootstrap.enums;

namespace Starcloud.KernelCore.Bootstrap;

public enum UpdateCoordinatorOutcome
{
    AllowLaunch,
    HandOffToUpdater,
    Blocked,
}

public sealed record UpdateCoordinatorResult(
    UpdateCoordinatorOutcome Outcome,
    UpdateGateDecision Decision,
    UpdateCheckResult CheckResult,
    string? Error);

public sealed class UpdateCoordinator
{
    private readonly CheckUpdate _checker;
    private readonly UpdatePolicy _policy;
    private readonly UpdateGateStore _gateStore;
    private readonly UpdateStager _stager;
    private readonly IUpdateHandoffLauncher _handoffLauncher;
    private readonly Version _currentVersion;
    private readonly Action<string>? _log;

    public UpdateCoordinator(
        CheckUpdate checker,
        UpdatePolicy policy,
        UpdateGateStore gateStore,
        UpdateStager stager,
        IUpdateHandoffLauncher handoffLauncher,
        string currentVersion,
        Action<string>? log = null)
    {
        if (!Version.TryParse(currentVersion, out var version))
        {
            throw new ArgumentException("Invalid current version.", nameof(currentVersion));
        }

        _checker = checker;
        _policy = policy;
        _gateStore = gateStore;
        _stager = stager;
        _handoffLauncher = handoffLauncher;
        _currentVersion = version;
        _log = log;
    }

    public async Task<UpdateCoordinatorResult> RunAsync(
        UpdateHandoffContext handoffContext,
        CancellationToken cancellationToken = default)
    {
        var checkResult = await _checker.CheckAsync(cancellationToken);
        var pending = _gateStore.Read();
        var decision = _policy.Evaluate(checkResult, pending, _currentVersion);

        _log?.Invoke(DescribeDecision(decision, checkResult));

        switch (decision.Action)
        {
            case UpdateGateAction.AllowLaunch:
            case UpdateGateAction.AllowLaunchWithOptionalUpdate:
                if (decision.ClearPendingMandatory)
                {
                    _gateStore.Clear();
                }

                return new UpdateCoordinatorResult(
                    UpdateCoordinatorOutcome.AllowLaunch,
                    decision,
                    checkResult,
                    null);

            case UpdateGateAction.BlockLaunch:
                return new UpdateCoordinatorResult(
                    UpdateCoordinatorOutcome.Blocked,
                    decision,
                    checkResult,
                    decision.Reason ?? checkResult.Error);

            case UpdateGateAction.InstallMandatoryUpdate:
                return await InstallMandatoryUpdateAsync(
                    checkResult,
                    pending,
                    decision,
                    handoffContext,
                    cancellationToken);

            default:
                return new UpdateCoordinatorResult(
                    UpdateCoordinatorOutcome.Blocked,
                    decision,
                    checkResult,
                    $"Unsupported update gate action: {decision.Action}");
        }
    }

    private async Task<UpdateCoordinatorResult> InstallMandatoryUpdateAsync(
        UpdateCheckResult checkResult,
        PendingMandatoryUpdate? pending,
        UpdateGateDecision decision,
        UpdateHandoffContext handoffContext,
        CancellationToken cancellationToken)
    {
        var manifest = checkResult.Status == UpdateCheckStatus.MandatoryUpdate
            ? checkResult.Manifest ?? pending?.Manifest
            : pending?.Manifest;

        if (manifest is null)
        {
            return new UpdateCoordinatorResult(
                UpdateCoordinatorOutcome.Blocked,
                decision,
                checkResult,
                "强制更新缺少可安装的清单信息，无法继续启动。");
        }

        _gateStore.Write(new PendingMandatoryUpdate(manifest, DateTimeOffset.UtcNow));

        try
        {
            var staged = await _stager.StageAsync(manifest, cancellationToken);
            var handoff = await _handoffLauncher.StartAsync(staged, handoffContext, cancellationToken);
            if (!handoff.Started)
            {
                return new UpdateCoordinatorResult(
                    UpdateCoordinatorOutcome.Blocked,
                    decision,
                    checkResult,
                    $"启动独立更新器失败：{handoff.Error}");
            }

            return new UpdateCoordinatorResult(
                UpdateCoordinatorOutcome.HandOffToUpdater,
                decision,
                checkResult,
                null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log?.Invoke($"强制更新准备失败，阻止启动 Zygote：{ex.Message}");
            return new UpdateCoordinatorResult(
                UpdateCoordinatorOutcome.Blocked,
                decision,
                checkResult,
                ex.Message);
        }
    }

    private static string DescribeDecision(
        UpdateGateDecision decision,
        UpdateCheckResult checkResult) => decision.Status switch
        {
            UpdateCheckStatus.UpToDate =>
                $"更新检查完成：当前版本已是最新（{decision.Reason}）。",
            UpdateCheckStatus.UpdateAvailable =>
                $"更新检查完成：存在可选更新 {checkResult.Manifest?.Version}（{decision.Reason}）。",
            UpdateCheckStatus.MandatoryUpdate =>
                $"更新检查完成：存在强制更新 {checkResult.Manifest?.Version ?? "-"}（{decision.Reason}）。",
            UpdateCheckStatus.Failed =>
                $"更新检查失败（{decision.Reason}）。",
            _ => $"更新检查状态：{decision.Status}（{decision.Reason}）。",
        };
}
