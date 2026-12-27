using System.ComponentModel;
using System.Diagnostics;
using Starcloud.Zygote.Contracts.dto;
using Starcloud.Zygote.Contracts.enums;

namespace Starcloud.Zygote.Contracts;

public sealed class ZygoteProcessSupervisor
{
    private static readonly TimeSpan BestEffortTimeout = TimeSpan.FromSeconds(5);

    public async Task<ZygoteLaunchResult> StartAsync(
        ZygoteStartOptions options,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.ExecutablePath))
        {
            return new ZygoteLaunchResult(
                ZygoteLaunchStatus.LaunchFailed,
                null,
                "Zygote executable path is empty.",
                null);
        }

        Process? process = null;
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = options.ExecutablePath,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            if (!string.IsNullOrWhiteSpace(options.WorkingDirectory))
            {
                startInfo.WorkingDirectory = options.WorkingDirectory;
            }
            foreach (var argument in options.Arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            process = new Process
            {
                StartInfo = startInfo,
            };

            if (!process.Start())
            {
                process.Dispose();
                return new ZygoteLaunchResult(
                    ZygoteLaunchStatus.LaunchFailed,
                    null,
                    "Failed to start Zygote process.",
                    null);
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            process?.Dispose();
            return new ZygoteLaunchResult(
                ZygoteLaunchStatus.LaunchFailed,
                null,
                ex.Message,
                null);
        }

        // 启动阶段：stderr 用可取消的后台任务持续消费，防止管道缓冲满阻塞子进程。
        // 该任务由 handle 在 dispose 时取消/协调；失败路径会等待它到结束。
        using var startupCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        startupCts.CancelAfter(options.EffectiveStartupTimeout);

        var stderrTask = ReadStderrLoopAsync(process.StandardError, startupCts.Token);

        try
        {
            while (true)
            {
                var line = await process.StandardOutput.ReadLineAsync(startupCts.Token);
                if (line is null)
                {
                    // stdout 关闭：进程退出，未报告就绪。
                    await WaitForExitBestEffortAsync(process).ConfigureAwait(false);
                    var stderr = await ReadStderrBestEffortAsync(stderrTask).ConfigureAwait(false);
                    var exitCode = process.HasExited ? process.ExitCode : (int?)null;
                    var error = string.IsNullOrWhiteSpace(stderr)
                        ? "Zygote exited before reporting readiness."
                        : $"Zygote exited before reporting readiness: {stderr.Trim()}";
                    process.Dispose();
                    return new ZygoteLaunchResult(
                        ZygoteLaunchStatus.ExitedBeforeReady,
                        exitCode,
                        error,
                        null);
                }

                if (ZygoteProcessProtocol.IsReadyLine(line))
                {
                    // 就绪：把 stdout/stderr 的持续消费交给 handle，
                    // 使用独立于 startupCts 的 token（startupCts 即将释放）。
                    var lifetimeCts = new CancellationTokenSource();
                    var drainTasks = new[]
                    {
                        DrainAsync(process.StandardOutput, lifetimeCts.Token),
                        DrainAsync(process.StandardError, lifetimeCts.Token),
                    };
                    return new ZygoteLaunchResult(
                        ZygoteLaunchStatus.Running,
                        null,
                        null,
                        new ZygoteProcessHandle(process, lifetimeCts, drainTasks));
                }
            }
        }
        catch (OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                await KillAndDisposeAsync(process, stderrTask).ConfigureAwait(false);
                throw;
            }

            await KillAndDisposeAsync(process, stderrTask).ConfigureAwait(false);
            return new ZygoteLaunchResult(
                ZygoteLaunchStatus.StartupTimedOut,
                null,
                $"Zygote did not report readiness within {options.EffectiveStartupTimeout}.",
                null);
        }
        catch
        {
            await KillAndDisposeAsync(process, stderrTask).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// 持续读 stderr 直到流结束或取消。内部吞掉所有异常，避免 unobserved task。
    /// </summary>
    private static async Task ReadStderrLoopAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        try
        {
            while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is not null)
            {
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (IOException)
        {
        }
    }

    private static async Task WaitForExitBestEffortAsync(Process process)
    {
        try
        {
            using var cts = new CancellationTokenSource(BestEffortTimeout);
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // 超时未退出：尽力杀掉，避免孤儿进程。
            TryKill(process);
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static async Task<string> ReadStderrBestEffortAsync(Task stderrTask)
    {
        try
        {
            await stderrTask.WaitAsync(BestEffortTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }

        return string.Empty;
    }

    private static async Task KillAndDisposeAsync(Process process, Task stderrTask)
    {
        TryKill(process);
        // 等 stderr 读取任务结束，避免它与 Dispose 竞争。
        try
        {
            await stderrTask.WaitAsync(BestEffortTimeout).ConfigureAwait(false);
        }
        catch (Exception)
        {
        }

        process.Dispose();
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (Win32Exception)
        {
        }
    }

    private static async Task DrainAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        try
        {
            while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is not null)
            {
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (IOException)
        {
        }
    }
}