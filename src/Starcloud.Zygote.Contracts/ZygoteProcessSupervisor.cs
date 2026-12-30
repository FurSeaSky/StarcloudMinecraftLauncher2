using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Starcloud.Ipc;
using Starcloud.Ipc.exception;
using Starcloud.Zygote.Contracts.consts;
using Starcloud.Zygote.Contracts.dto;
using Starcloud.Zygote.Contracts.enums;

namespace Starcloud.Zygote.Contracts;

public sealed class ZygoteProcessSupervisor
{
    private const int MaxDiagnosticChars = 4096;
    private static readonly TimeSpan BestEffortTimeout = TimeSpan.FromSeconds(5);

    private readonly Action<ZygoteProcessOutputLine>? _output;
    private int _outputFailureReported;

    public ZygoteProcessSupervisor(Action<ZygoteProcessOutputLine>? output = null)
    {
        _output = output;
    }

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

        var endpointPath = IpcSocketPath.CreateTemporary("starcloud-zygote");
        IpcSocketServer server;
        try
        {
            server = new IpcSocketServer(endpointPath);
        }
        catch (IpcException ex)
        {
            return new ZygoteLaunchResult(
                ZygoteLaunchStatus.LaunchFailed,
                null,
                ex.Message,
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
            startInfo.ArgumentList.Add(ZygoteProcessProtocol.IpcEndpointOption);
            startInfo.ArgumentList.Add(endpointPath);

            process = new Process { StartInfo = startInfo };

            if (!process.Start())
            {
                process.Dispose();
                await server.DisposeAsync().ConfigureAwait(false);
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
            await server.DisposeAsync().ConfigureAwait(false);
            return new ZygoteLaunchResult(
                ZygoteLaunchStatus.LaunchFailed,
                null,
                ex.Message,
                null);
        }

        var lifetimeCts = new CancellationTokenSource();
        var startupCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetimeCts.Token);
        startupCts.CancelAfter(options.EffectiveStartupTimeout);

        var stderrBuffer = new BoundedTextBuffer(MaxDiagnosticChars);
        var stderrTask = DrainAsync(process.StandardError, stderrBuffer, isStandardError: true, lifetimeCts.Token);
        var stdoutTask = DrainAsync(process.StandardOutput, null, isStandardError: false, lifetimeCts.Token);

        IpcSocketConnection? connection = null;
        try
        {
            var acceptTask = server.AcceptAsync(startupCts.Token);
            var exitTask = process.WaitForExitAsync(startupCts.Token);
            var first = await Task.WhenAny(acceptTask, exitTask).ConfigureAwait(false);

            if (first == exitTask)
            {
                if (!exitTask.IsCompletedSuccessfully)
                {
                    await exitTask.ConfigureAwait(false);
                }

                startupCts.Cancel();
                var exitCode = process.HasExited ? process.ExitCode : (int?)null;
                var stderr = await ReadDiagnosticsAsync(stderrTask, stderrBuffer).ConfigureAwait(false);
                var error = string.IsNullOrWhiteSpace(stderr)
                    ? "Zygote exited before IPC handshake."
                    : $"Zygote exited before IPC handshake: {stderr}";
                lifetimeCts.Cancel();
                await ObserveAsync(acceptTask).ConfigureAwait(false);
                await ObserveAsync(exitTask).ConfigureAwait(false);
                await BestEffortAsync(Task.WhenAll(stdoutTask, stderrTask)).ConfigureAwait(false);
                await server.DisposeAsync().ConfigureAwait(false);
                startupCts.Dispose();
                lifetimeCts.Dispose();
                process.Dispose();
                return new ZygoteLaunchResult(
                    ZygoteLaunchStatus.ExitedBeforeReady,
                    exitCode,
                    error,
                    null);
            }

            connection = await acceptTask.ConfigureAwait(false);
            await server.DisposeAsync().ConfigureAwait(false);

            var client = new ZygoteControlClient(connection);
            await client.HandshakeAsync(Environment.ProcessId, startupCts.Token).ConfigureAwait(false);

            startupCts.CancelAfter(Timeout.Infinite);
            _ = ObserveExitAndDisposeAsync(exitTask, startupCts);
            return new ZygoteLaunchResult(
                ZygoteLaunchStatus.Running,
                null,
                null,
                new ZygoteProcessHandle(process, connection, lifetimeCts, new[] { stdoutTask, stderrTask }));
        }
        catch (OperationCanceledException)
        {
            var cancelledByHost = cancellationToken.IsCancellationRequested;
            await CleanupFailedStartAsync(process, connection, server, stderrTask, stdoutTask, lifetimeCts).ConfigureAwait(false);
            startupCts.Dispose();
            if (cancelledByHost)
            {
                throw;
            }

            return new ZygoteLaunchResult(
                ZygoteLaunchStatus.StartupTimedOut,
                null,
                $"Zygote did not complete IPC handshake within {options.EffectiveStartupTimeout}.",
                null);
        }
        catch (IpcException ex)
        {
            var exitCode = process.HasExited ? process.ExitCode : (int?)null;
            await CleanupFailedStartAsync(process, connection, server, stderrTask, stdoutTask, lifetimeCts).ConfigureAwait(false);
            startupCts.Dispose();
            return new ZygoteLaunchResult(
                ZygoteLaunchStatus.HandshakeFailed,
                exitCode,
                ex.Message,
                null);
        }
        catch
        {
            await CleanupFailedStartAsync(process, connection, server, stderrTask, stdoutTask, lifetimeCts).ConfigureAwait(false);
            startupCts.Dispose();
            throw;
        }
    }

    private static async Task<string> ReadDiagnosticsAsync(Task stderrTask, BoundedTextBuffer buffer)
    {
        await BestEffortAsync(stderrTask).ConfigureAwait(false);
        return buffer.ToString();
    }

    private async Task DrainAsync(
        StreamReader reader,
        BoundedTextBuffer? buffer,
        bool isStandardError,
        CancellationToken cancellationToken)
    {
        try
        {
            while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
            {
                buffer?.Append(line + Environment.NewLine);
                ForwardOutputSafely(new ZygoteProcessOutputLine(line, isStandardError));
            }
        }
        catch (OperationCanceledException)
        {
            // 退出/失败路径会取消读取任务。
        }
        catch (ObjectDisposedException)
        {
            // 进程句柄已释放。
        }
        catch (IOException)
        {
            // 子进程管道关闭。
        }
    }

    private void ForwardOutputSafely(ZygoteProcessOutputLine line)
    {
        if (_output is null)
        {
            return;
        }

        try
        {
            _output(line);
        }
        catch (Exception ex)
        {
            // 日志接收端故障不能停止排空子进程管道，否则可能反向阻塞 Zygote。
            if (Interlocked.Exchange(ref _outputFailureReported, 1) == 0)
            {
                try
                {
                    Console.Error.WriteLine(
                        $"[ZygoteProcessSupervisor] 输出转发回调失败（后续同类错误不再重复输出）：{ex}");
                }
                catch (Exception diagnosticException) when (
                    diagnosticException is IOException or ObjectDisposedException)
                {
                    Interlocked.Exchange(ref _outputFailureReported, 2);
                }
            }
        }
    }

    private static async Task ObserveExitAndDisposeAsync(Task exitTask, CancellationTokenSource startupCts)
    {
        await ObserveAsync(exitTask).ConfigureAwait(false);
        startupCts.Dispose();
    }

    private static async Task ObserveAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // 启动失败时等待任务被取消属于预期。
        }
        catch (IOException)
        {
            // 进程退出后等待任务可能因句柄释放失败。
        }
        catch (InvalidOperationException)
        {
            // 进程已释放。
        }
    }

    private static async Task BestEffortAsync(Task task)
    {
        try
        {
            await task.WaitAsync(BestEffortTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // 进程未在时限内退出/排空，继续走强制清理。
        }
        catch (Exception)
        {
            // 清理阶段只保证资源释放，原始错误已由调用方保留。
        }
    }

    private static async Task CleanupFailedStartAsync(
        Process process,
        IpcSocketConnection? connection,
        IpcSocketServer server,
        Task stderrTask,
        Task stdoutTask,
        CancellationTokenSource lifetimeCts)
    {
        TryKill(process);
        lifetimeCts.Cancel();
        await server.DisposeAsync().ConfigureAwait(false);
        if (connection is not null)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
        }

        await BestEffortAsync(Task.WhenAll(stderrTask, stdoutTask)).ConfigureAwait(false);
        lifetimeCts.Dispose();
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

    private sealed class BoundedTextBuffer
    {
        private readonly int _maxChars;
        private readonly StringBuilder _builder = new();
        private readonly object _sync = new();

        public BoundedTextBuffer(int maxChars)
        {
            _maxChars = maxChars;
        }

        public void Append(string text)
        {
            lock (_sync)
            {
                _builder.Append(text);
                if (_builder.Length > _maxChars)
                {
                    _builder.Remove(0, _builder.Length - _maxChars);
                }
            }
        }

        public override string ToString()
        {
            lock (_sync)
            {
                return _builder.ToString().Trim();
            }
        }
    }
}
