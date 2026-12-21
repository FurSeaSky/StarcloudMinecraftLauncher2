using System.Text.Json;
using Starcloud.Kernel.KernelFeatures.KernelUpdate;

namespace Starcloud.Kernel.Supervision;

public sealed class KernelSupervisor : IKernelSupervisor
{
    private readonly IKernelProcessFactory _processFactory;
    private readonly ICrashDiagnosticsCollector _diagnostics;
    private readonly SupervisorOptions _options;
    private readonly CancellationTokenSource _stopSource = new();
    private readonly object _gate = new();
    private IKernelProcess? _current;
    private bool _stopRequested;

    public KernelSupervisor(
        IKernelProcessFactory processFactory,
        ICrashDiagnosticsCollector diagnostics,
        SupervisorOptions options)
    {
        _processFactory = processFactory;
        _diagnostics = diagnostics;
        _options = options;
    }

    public KernelState State { get; private set; } = KernelState.Stopped;
    public event Action<KernelState>? StateChanged;
    public event Action<CrashDiagnostics>? CrashCollected;

    public async Task<KernelRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopSource.Token);
        var token = linked.Token;
        var startCount = 0;
        var crashCount = 0;
        var consecutiveCrashes = 0;
        ZygoteExitInfo? lastCrash = null;

        while (!token.IsCancellationRequested)
        {
            SetState(KernelState.Starting);
            IKernelProcess process;
            try
            {
                process = _processFactory.Create(_options.ZygoteStartInfo);
                _current = process;
                process.Start();
                startCount++;
                SetState(KernelState.Running);
            }
            catch (Exception ex)
            {
                _options.Log?.Invoke($"Zygote 启动失败：{ex.Message}");
                crashCount++;
                lastCrash = new ZygoteExitInfo(0, -1, DateTimeOffset.UtcNow, TimeSpan.Zero);
                var decision = RestartPolicy.Decide(_options, ++consecutiveCrashes, TimeSpan.Zero);
                if (!decision.ShouldRestart)
                {
                    SetState(KernelState.Faulted);
                    return new KernelRunResult(KernelState.Faulted, startCount, crashCount, lastCrash);
                }
                if (!await DelayAsync(decision.Delay, token))
                {
                    break;
                }
                continue;
            }

            try
            {
                await process.WaitForExitAsync(token);
            }
            catch (OperationCanceledException)
            {
                process.TryKill();
            }

            var uptime = process.Uptime;
            var pid = process.Id;
            var exitCode = process.HasExited ? process.ExitCode : -1;
            process.Dispose();
            _current = null;

            if (_stopRequested || token.IsCancellationRequested)
            {
                break;
            }

            var exitInfo = new ZygoteExitInfo(pid, exitCode, DateTimeOffset.UtcNow, uptime);
            lastCrash = exitInfo;
            crashCount++;
            _options.Log?.Invoke($"Zygote 异常退出（pid={pid}，exit={exitCode}，运行 {uptime.TotalSeconds:F1}s）");
            try
            {
                var report = await _diagnostics.CollectAsync(exitInfo, token);
                CrashCollected?.Invoke(report);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _options.Log?.Invoke($"崩溃诊断收集失败：{ex.Message}");
            }

            if (uptime >= _options.StableRunDuration)
            {
                consecutiveCrashes = 0;
                _options.Log?.Invoke($"Zygote 稳定运行 {uptime.TotalSeconds:F0}s 后退出，重置连续崩溃计数");
            }
            else
            {
                consecutiveCrashes++;
            }

            var restart = RestartPolicy.Decide(_options, consecutiveCrashes, uptime);
            if (!restart.ShouldRestart)
            {
                _options.Log?.Invoke($"连续崩溃达到上限（{consecutiveCrashes}），停止重启 Zygote");
                SetState(KernelState.Faulted);
                return new KernelRunResult(KernelState.Faulted, startCount, crashCount, lastCrash);
            }

            SetState(KernelState.Restarting);
            if (!await DelayAsync(restart.Delay, token))
            {
                break;
            }
        }

        SetState(KernelState.Stopped);
        return new KernelRunResult(KernelState.Stopped, startCount, crashCount, lastCrash);
    }

    public async Task StopAsync()
    {
        _stopRequested = true;
        await _stopSource.CancelAsync();
        IKernelProcess? current;
        lock (_gate)
        {
            current = _current;
        }
        current?.TryKill();
    }

    private async Task<bool> DelayAsync(TimeSpan delay, CancellationToken token)
    {
        try
        {
            if (_options.Delay is not null)
            {
                await _options.Delay(delay, token);
            }
            else if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, token);
            }
            return !token.IsCancellationRequested;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private void SetState(KernelState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }
}
