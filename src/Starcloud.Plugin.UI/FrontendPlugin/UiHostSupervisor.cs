using Starcloud.Frontend.Abstractions.Contracts;
using Starcloud.Frontend.Abstractions.Ipc;
using Starcloud.Plugin.UI.Ipc;

namespace Starcloud.Plugin.UI.FrontendPlugin;

public sealed class ProcessUiHostProcessFactory : IUiHostProcessFactory
{
    public IUiHostProcess Start(UiHostLaunchOptions options, string dataRoot)
    {
        if (!File.Exists(options.ExecutablePath))
        {
            throw new FileNotFoundException($"UI Host 可执行文件不存在：{options.ExecutablePath}", options.ExecutablePath);
        }
        var startInfo = new System.Diagnostics.ProcessStartInfo(options.ExecutablePath)
        {
            WorkingDirectory = options.WorkingDirectory ?? Path.GetDirectoryName(Path.GetFullPath(options.ExecutablePath))!,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in options.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
        startInfo.Environment["STARCLOUD_DATA_DIR"] = dataRoot;
        var process = System.Diagnostics.Process.Start(startInfo) ?? throw new InvalidOperationException($"无法启动 UI Host：{options.ExecutablePath}");
        return new ProcessUiHostProcess(process);
    }

    private sealed class ProcessUiHostProcess(System.Diagnostics.Process process) : IUiHostProcess
    {
        public int Id => process.Id;
        public bool HasExited => process.HasExited;
        public int ExitCode => process.ExitCode;
        public Stream StandardOutput => process.StandardOutput.BaseStream;
        public Stream StandardInput => process.StandardInput.BaseStream;

        public async Task WaitForExitAsync(CancellationToken cancellationToken = default) =>
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        public async Task KillAsync()
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().ConfigureAwait(false);
            }
        }

        public ValueTask DisposeAsync()
        {
            process.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}

public sealed class UiHostSupervisor : IUiHostSupervisor
{
    private readonly UiHostLaunchOptions _options;
    private readonly IUiHostProcessFactory _factory;
    private readonly FrontendIpcBridge _bridge;
    private readonly string _dataRoot;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
    private readonly List<UiHostExitInfo> _exits = [];
    private IUiHostProcess? _process;
    private CancellationTokenSource? _runCts;
    private Task? _runTask;

    public UiHostSupervisor(UiHostLaunchOptions options, FrontendIpcBridge bridge, string dataRoot, IUiHostProcessFactory? factory = null, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _options = options;
        _bridge = bridge;
        _dataRoot = dataRoot;
        _factory = factory ?? new ProcessUiHostProcessFactory();
        _delay = delay ?? Task.Delay;
    }

    public bool IsRunning => _process is { HasExited: false };

    public int RestartCount { get; private set; }

    public IReadOnlyList<UiHostExitInfo> Exits
    {
        get
        {
            lock (_exits)
            {
                return _exits.ToArray();
            }
        }
    }

    public event Action<UiHostExitInfo>? HostExited;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_runTask is not null)
            {
                return;
            }
            _runCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var process = StartProcess();
            _runTask = MonitorAsync(process, _runCts.Token);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    private IUiHostProcess StartProcess()
    {
        var process = _factory.Start(_options, _dataRoot);
        _process = process;
        var channel = new StreamFrontendChannel(new DuplexStream(process.StandardInput, process.StandardOutput));
        _bridge.Attach(channel);
        _ = PumpAsync(channel, process);
        return process;
    }

    private async Task PumpAsync(IFrontendChannel channel, IUiHostProcess process)
    {
        try
        {
            await foreach (var message in channel.ReadAllAsync().ConfigureAwait(false))
            {
                if (message.Type == FrontendIpcProtocol.MessageEvent)
                {
                    continue;
                }
                var response = await _bridge.HandleAsync(message).ConfigureAwait(false);
                await channel.SendAsync(response).ConfigureAwait(false);
            }
        }
        catch (Exception) when (!process.HasExited)
        {
            await process.KillAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Host already exited; monitor handles the exit report.
        }
        finally
        {
            _bridge.Detach(channel);
            await channel.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task MonitorAsync(IUiHostProcess first, CancellationToken cancellationToken)
    {
        var process = first;
        try
        {
            while (true)
            {
                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
                var exit = new UiHostExitInfo(process.ExitCode, DateTimeOffset.UtcNow);
                lock (_exits)
                {
                    _exits.Add(exit);
                }
                HostExited?.Invoke(exit);
                await process.DisposeAsync().ConfigureAwait(false);
                _process = null;
                if (cancellationToken.IsCancellationRequested || RestartCount >= _options.MaxRestarts)
                {
                    break;
                }
                RestartCount++;
                await _delay(_options.RestartDelay, cancellationToken).ConfigureAwait(false);
                process = StartProcess();
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _runTask = null;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        Task? runTask;
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_runCts is null)
            {
                return;
            }
            await _runCts.CancelAsync().ConfigureAwait(false);
            if (_process is { } process)
            {
                await process.KillAsync().ConfigureAwait(false);
            }
            runTask = _runTask;
        }
        finally
        {
            _lifecycleGate.Release();
        }
        if (runTask is not null)
        {
            try
            {
                await runTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }
        _runCts?.Dispose();
        _runCts = null;
        _process = null;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _lifecycleGate.Dispose();
    }

    private sealed class DuplexStream(Stream write, Stream read) : Stream
    {
        public override bool CanRead => read.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => write.CanWrite;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => write.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => write.FlushAsync(cancellationToken);
        public override int Read(byte[] buffer, int offset, int count) => read.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => read.ReadAsync(buffer, cancellationToken);
        public override void Write(byte[] buffer, int offset, int count) => write.Write(buffer, offset, count);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => write.WriteAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
