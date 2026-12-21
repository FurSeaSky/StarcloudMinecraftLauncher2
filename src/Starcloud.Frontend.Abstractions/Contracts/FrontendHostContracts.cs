using Starcloud.Frontend.Abstractions.Ipc;

namespace Starcloud.Frontend.Abstractions.Contracts;

/// <summary>Contract surface a UI Host talks to via its owning frontend plugin; never Zygote internals.</summary>
public interface IFrontendHost
{
    Task<FrontendResponse> RequestAsync(FrontendRequest request, CancellationToken cancellationToken = default);
    event Action<FrontendEventMessage>? EventReceived;
}

public sealed record UiHostLaunchOptions
{
    public required string ExecutablePath { get; init; }
    public IReadOnlyList<string> Arguments { get; init; } = ["--frontend-ipc"];
    public string? WorkingDirectory { get; init; }
    public string? DataRoot { get; init; }
    public int MaxRestarts { get; init; } = 3;
    public TimeSpan RestartDelay { get; init; } = TimeSpan.FromSeconds(1);
}

public sealed record UiHostExitInfo(int ExitCode, DateTimeOffset ExitedAt);

public interface IUiHostProcess : IAsyncDisposable
{
    int Id { get; }
    bool HasExited { get; }
    int ExitCode { get; }
    Stream StandardOutput { get; }
    Stream StandardInput { get; }
    Task WaitForExitAsync(CancellationToken cancellationToken = default);
    Task KillAsync();
}

public interface IUiHostProcessFactory
{
    IUiHostProcess Start(UiHostLaunchOptions options, string dataRoot);
}

public interface IUiHostSupervisor : IAsyncDisposable
{
    bool IsRunning { get; }
    int RestartCount { get; }
    IReadOnlyList<UiHostExitInfo> Exits { get; }
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}

public static class FrontendServiceOperations
{
    public const string HostStatusContract = "starcloud.frontend";
    public const string HostStatusOperation = "status";
    public const string HostEventContract = "starcloud.frontend.events";
    public const string HostEventOperation = "publish";
}
