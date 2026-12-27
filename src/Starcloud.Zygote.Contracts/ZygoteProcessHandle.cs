using System.ComponentModel;
using System.Diagnostics;

namespace Starcloud.Zygote.Contracts;

public sealed class ZygoteProcessHandle : IAsyncDisposable
{
    private readonly Process _process;
    private readonly CancellationTokenSource _lifetimeCts;
    private readonly Task[] _drainTasks;

    internal ZygoteProcessHandle(Process process, CancellationTokenSource lifetimeCts, Task[] drainTasks)
    {
        _process = process;
        _lifetimeCts = lifetimeCts;
        _drainTasks = drainTasks;
    }

    public int Id => _process.Id;

    public bool HasExited => _process.HasExited;

    public int ExitCode => _process.ExitCode;

    public Task WaitForExitAsync(CancellationToken cancellationToken = default) =>
        _process.WaitForExitAsync(cancellationToken);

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
        catch (Win32Exception)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        Kill();

        // 取消 drain，避免与 Dispose 竞争读取已释放流。
        try
        {
            _lifetimeCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        await Task.WhenAll(_drainTasks).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        _lifetimeCts.Dispose();
        _process.Dispose();
    }
}