namespace Starcloud.Zygote.Contracts.enums;

public sealed record ZygoteStartOptions(
    string ExecutablePath,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory = null,
    TimeSpan? StartupTimeout = null)
{
    public TimeSpan EffectiveStartupTimeout => StartupTimeout ?? TimeSpan.FromSeconds(15);
}
