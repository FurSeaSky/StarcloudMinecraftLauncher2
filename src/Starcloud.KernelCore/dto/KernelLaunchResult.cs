using Starcloud.KernelCore.Update;
using Starcloud.KernelCore.Update.enums;

namespace Starcloud.KernelCore.dto;

public sealed record KernelLaunchResult(KernelRunOutcome Outcome, string? Error);