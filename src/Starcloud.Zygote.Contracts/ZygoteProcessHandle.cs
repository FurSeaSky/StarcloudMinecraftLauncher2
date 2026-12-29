using System.Diagnostics;
using Starcloud.Ipc;
using Starcloud.Ipc.exception;

namespace Starcloud.Zygote.Contracts;

public sealed class ZygoteProcessHandle : IAsyncDisposable
{
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(5);

    private readonly Process _process;
    private readonly IpcSocketConnection _connection;
    private readonly CancellationTokenSource _lifetimeCts;
    private readonly Task[] _drainTasks;

    internal ZygoteProcessHandle(
        Process process,
        IpcSocketConnection connection,
        CancellationTokenSource lifetimeCts,
        Task[] drainTasks)
    {
        _process = process;
        _connection = connection;
        _lifetimeCts = lifetimeCts;
        _drainTasks = drainTasks;
    }

    public int Id => _process.Id;

    public bool HasExited => _process.HasExited;

    public int ExitCode => _process.ExitCode;

    public Task WaitForExitAsync(CancellationToken cancellationToken = default) =>
        _process.WaitForExitAsync(cancellationToken);

    public async Task<bool> RequestShutdownAsync(CancellationToken cancellationToken = default)
    {
        var client = new ZygoteControlClient(_connection);
        try
        {
            await client.RequestShutdownAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IpcException or ObjectDisposedException)
        {
            return false;
        }
    }

    public async Task<bool> ShutdownGracefullyAsync(CancellationToken cancellationToken = default)
    {
        if (_process.HasExited)
        {
            return true;
        }

        try
        {
            await RequestShutdownAsync(cancellationToken).ConfigureAwait(false);
            using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            waitCts.CancelAfter(ShutdownTimeout);
            await _process.WaitForExitAsync(waitCts.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    public void Kill()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        Kill();

        try
        {
            _lifetimeCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        await _connection.DisposeAsync().ConfigureAwait(false);

        try
        {
            await Task.WhenAll(_drainTasks).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
        }

        _lifetimeCts.Dispose();
        _process.Dispose();
    }
}
