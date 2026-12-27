using Starcloud.KernelCore.Update;
using Starcloud.KernelCore.Update.enums;

namespace Starcloud.KernelCore.consts;

public static class KernelExitCodes
{
    public const int Success = 0;
    public const int BlockedByUpdateGate = 20;
    public const int UpdateHandoff = 21;
    public const int ZygoteLaunchFailed = 30;
    public const int ZygoteStartupTimedOut = 31;
    public const int ZygoteExitedUnexpectedly = 32;
    public const int Cancelled = 33;
    public const int InvalidArguments = 2;

    public static int FromOutcome(KernelRunOutcome outcome) => outcome switch
    {
        KernelRunOutcome.ZygoteExitedNormally => Success,
        KernelRunOutcome.UpdateHandoff => UpdateHandoff,
        KernelRunOutcome.BlockedByUpdateGate => BlockedByUpdateGate,
        KernelRunOutcome.ZygoteLaunchFailed => ZygoteLaunchFailed,
        KernelRunOutcome.ZygoteStartupTimedOut => ZygoteStartupTimedOut,
        KernelRunOutcome.ZygoteExitedUnexpectedly => ZygoteExitedUnexpectedly,
        KernelRunOutcome.Cancelled => Cancelled,
        _ => ZygoteExitedUnexpectedly,
    };
}
