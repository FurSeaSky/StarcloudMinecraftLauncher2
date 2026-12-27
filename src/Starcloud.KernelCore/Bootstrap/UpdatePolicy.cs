using Starcloud.KernelCore.Bootstrap.enums;

namespace Starcloud.KernelCore.Bootstrap;

public enum UpdateCheckFailureBehavior
{
    ContinueLaunch,
    BlockLaunch,
}

public sealed record UpdatePolicyOptions
{
    public UpdateCheckFailureBehavior CheckFailureBehavior { get; init; } =
        UpdateCheckFailureBehavior.ContinueLaunch;
}

public enum UpdateGateAction
{
    AllowLaunch,
    AllowLaunchWithOptionalUpdate,
    InstallMandatoryUpdate,
    BlockLaunch,
}

public sealed record UpdateGateDecision(
    UpdateCheckStatus Status,
    UpdateGateAction Action,
    bool IsMandatory,
    bool ClearPendingMandatory,
    string? Reason);

public sealed class UpdatePolicy
{
    private readonly UpdatePolicyOptions _options;

    public UpdatePolicy(UpdatePolicyOptions? options = null)
    {
        _options = options ?? new UpdatePolicyOptions();
    }

    public UpdateGateDecision Evaluate(
        UpdateCheckResult checkResult,
        PendingMandatoryUpdate? pendingMandatory,
        Version currentVersion)
    {
        if (pendingMandatory is not null
            && Version.TryParse(pendingMandatory.Manifest.Version, out var pendingVersion)
            && pendingVersion > currentVersion)
        {
            return new UpdateGateDecision(
                UpdateCheckStatus.MandatoryUpdate,
                UpdateGateAction.InstallMandatoryUpdate,
                true,
                false,
                "此前已确认的强制更新尚未完成安装。");
        }

        var clearPending = pendingMandatory is not null;

        switch (checkResult.Status)
        {
            case UpdateCheckStatus.MandatoryUpdate:
                return new UpdateGateDecision(
                    UpdateCheckStatus.MandatoryUpdate,
                    UpdateGateAction.InstallMandatoryUpdate,
                    true,
                    false,
                    "更新清单或版本约束要求强制更新。");

            case UpdateCheckStatus.UpToDate:
                return new UpdateGateDecision(
                    UpdateCheckStatus.UpToDate,
                    UpdateGateAction.AllowLaunch,
                    false,
                    clearPending,
                    "当前版本已满足更新清单要求。");

            case UpdateCheckStatus.UpdateAvailable:
                return new UpdateGateDecision(
                    UpdateCheckStatus.UpdateAvailable,
                    UpdateGateAction.AllowLaunchWithOptionalUpdate,
                    false,
                    clearPending,
                    "存在可选更新，不阻止启动。");

            case UpdateCheckStatus.Failed:
                if (_options.CheckFailureBehavior == UpdateCheckFailureBehavior.BlockLaunch)
                {
                    return new UpdateGateDecision(
                        UpdateCheckStatus.Failed,
                        UpdateGateAction.BlockLaunch,
                        false,
                        false,
                        checkResult.Error ?? "更新检查失败，按策略阻止启动。");
                }

                return new UpdateGateDecision(
                    UpdateCheckStatus.Failed,
                    UpdateGateAction.AllowLaunch,
                    false,
                    clearPending,
                    checkResult.Error ?? "更新检查失败，按策略继续启动。");

            default:
                return new UpdateGateDecision(
                    checkResult.Status,
                    UpdateGateAction.BlockLaunch,
                    false,
                    false,
                    $"未知的更新检查状态：{checkResult.Status}");
        }
    }
}
