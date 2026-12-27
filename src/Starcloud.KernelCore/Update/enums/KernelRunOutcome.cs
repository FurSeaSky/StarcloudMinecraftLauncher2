namespace Starcloud.KernelCore.Update.enums;

public enum KernelRunOutcome
{
    ZygoteExitedNormally,
    UpdateHandoff,
    BlockedByUpdateGate,
    ZygoteLaunchFailed,
    ZygoteStartupTimedOut,
    ZygoteExitedUnexpectedly,
    Cancelled,
}
