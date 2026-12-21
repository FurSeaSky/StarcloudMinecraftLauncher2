using System.Diagnostics;

namespace Starcloud.Kernel.Supervision;

public sealed class SystemKernelProcessFactory : IKernelProcessFactory
{
    public IKernelProcess Create(KernelProcessStartInfo startInfo) => new SystemKernelProcess(startInfo);
}

public sealed class SystemKernelProcess : IKernelProcess
{
    private readonly Process _process;
    private readonly Stopwatch _clock = new();

    public SystemKernelProcess(KernelProcessStartInfo startInfo)
    {
        var info = new ProcessStartInfo(startInfo.FileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = false,
            RedirectStandardError = false,
        };
        foreach (var argument in startInfo.Arguments)
        {
            info.ArgumentList.Add(argument);
        }
        if (!string.IsNullOrWhiteSpace(startInfo.WorkingDirectory))
        {
            info.WorkingDirectory = startInfo.WorkingDirectory;
        }
        _process = new Process { StartInfo = info, EnableRaisingEvents = true };
    }

    public int Id => _process.Id;
    public bool HasExited => _process.HasExited;
    public int ExitCode => _process.ExitCode;
    public TimeSpan Uptime => _clock.Elapsed;

    public void Start()
    {
        _clock.Restart();
        _process.Start();
    }

    public async Task WaitForExitAsync(CancellationToken cancellationToken = default)
    {
        await _process.WaitForExitAsync(cancellationToken);
    }

    public bool TryKill()
    {
        if (_process.HasExited)
        {
            return false;
        }
        _process.Kill(entireProcessTree: true);
        return true;
    }

    public void Dispose() => _process.Dispose();
}
