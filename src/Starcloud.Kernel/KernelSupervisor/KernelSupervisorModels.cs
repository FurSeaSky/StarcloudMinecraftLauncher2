namespace Starcloud.Kernel.Supervision;

public enum KernelState
{
    Stopped,
    Starting,
    Running,
    Restarting,
    Faulted,
}

public sealed record KernelProcessStartInfo(string FileName, IReadOnlyList<string> Arguments, string? WorkingDirectory = null);

public sealed record ZygoteExitInfo(int ProcessId, int ExitCode, DateTimeOffset ExitedAt, TimeSpan Uptime);

public sealed record CrashDiagnostics(
    int ProcessId,
    int ExitCode,
    DateTimeOffset CollectedAt,
    string OutputDirectory,
    IReadOnlyList<string> CollectedFiles);

public sealed record KernelRunResult(
    KernelState FinalState,
    int StartCount,
    int CrashCount,
    ZygoteExitInfo? LastCrash);

public sealed record SupervisorOptions
{
    public required KernelProcessStartInfo ZygoteStartInfo { get; init; }
    public string DiagnosticsDirectory { get; init; } = "diagnostics";
    public int MaxConsecutiveCrashes { get; init; } = 3;
    public TimeSpan InitialRestartDelay { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan MaxRestartDelay { get; init; } = TimeSpan.FromSeconds(30);
    public double BackoffMultiplier { get; init; } = 2;
    public TimeSpan StableRunDuration { get; init; } = TimeSpan.FromMinutes(1);
    public Func<TimeSpan, CancellationToken, Task>? Delay { get; init; }
    public Action<string>? Log { get; init; }
}

public sealed record RestartDecision(bool ShouldRestart, bool Exhausted, TimeSpan Delay);

public static class RestartPolicy
{
    public static RestartDecision Decide(SupervisorOptions options, int consecutiveCrashes, TimeSpan uptime)
    {
        if (consecutiveCrashes >= options.MaxConsecutiveCrashes)
        {
            return new RestartDecision(false, true, TimeSpan.Zero);
        }

        var exponent = Math.Max(0, consecutiveCrashes - 1);
        var raw = options.InitialRestartDelay.TotalMilliseconds * Math.Pow(options.BackoffMultiplier, exponent);
        var delayMs = Math.Clamp(raw, options.InitialRestartDelay.TotalMilliseconds, options.MaxRestartDelay.TotalMilliseconds);
        return new RestartDecision(true, false, TimeSpan.FromMilliseconds(delayMs));
    }
}

public interface IKernelProcess : IDisposable
{
    int Id { get; }
    bool HasExited { get; }
    int ExitCode { get; }
    TimeSpan Uptime { get; }
    void Start();
    Task WaitForExitAsync(CancellationToken cancellationToken = default);
    bool TryKill();
}

public interface IKernelProcessFactory
{
    IKernelProcess Create(KernelProcessStartInfo startInfo);
}

public interface ICrashDiagnosticsCollector
{
    Task<CrashDiagnostics> CollectAsync(ZygoteExitInfo exitInfo, CancellationToken cancellationToken = default);
}

public interface IKernelSupervisor
{
    KernelState State { get; }
    event Action<KernelState>? StateChanged;
    event Action<CrashDiagnostics>? CrashCollected;
    Task<KernelRunResult> RunAsync(CancellationToken cancellationToken = default);
    Task StopAsync();
}
