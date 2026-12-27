using Starcloud.Zygote.Contracts.enums;

namespace Starcloud.Zygote.Contracts.dto;

public sealed record ZygoteLaunchResult(
    ZygoteLaunchStatus Status,
    int? ExitCode,
    string? Error,
    ZygoteProcessHandle? Handle);