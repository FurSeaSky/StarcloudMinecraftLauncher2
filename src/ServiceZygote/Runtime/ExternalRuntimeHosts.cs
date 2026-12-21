using System.Diagnostics;
using ServiceZygote.Communication;
using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Runtime;

namespace ServiceZygote.Runtime;

public abstract class ExternalRuntimeHostBase(PluginRuntimeType runtimeType) : IExternalRuntimeHost
{
    private IIpcChannel? _channel;
    private bool _running;
    private bool _disposed;

    public PluginRuntimeType RuntimeType { get; } = runtimeType;
    public bool IsRunning => _running && !_disposed;

    protected abstract Task<IIpcChannel> ConnectCoreAsync(CancellationToken cancellationToken);

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_running)
        {
            return;
        }
        _channel = await ConnectCoreAsync(cancellationToken).ConfigureAwait(false);
        _running = true;
    }

    public virtual async Task StopAsync(CancellationToken cancellationToken = default)
    {
        _running = false;
        if (_channel is not null)
        {
            await _channel.DisposeAsync().ConfigureAwait(false);
            _channel = null;
        }
    }

    public async Task SendAsync(IpcMessage message, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!IsRunning || _channel is null)
        {
            throw new InvalidOperationException($"运行时 {RuntimeType} 未启动");
        }
        await _channel.SendAsync(message, cancellationToken).ConfigureAwait(false);
    }

    public IAsyncEnumerable<IpcMessage> ReadAllAsync(CancellationToken cancellationToken = default)
    {
        if (!IsRunning || _channel is null)
        {
            throw new InvalidOperationException($"运行时 {RuntimeType} 未启动");
        }
        return _channel.ReadAllAsync(cancellationToken);
    }

    public virtual async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        await StopAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }
}

public sealed class ProcessExternalRuntimeHost : ExternalRuntimeHostBase
{
    private readonly ProcessStartInfo _startInfo;
    private readonly IIpcMessageCodec _codec;
    private Process? _process;

    public ProcessExternalRuntimeHost(PluginRuntimeType runtimeType, ProcessStartInfo startInfo, IIpcMessageCodec codec)
        : base(runtimeType)
    {
        _startInfo = startInfo;
        _codec = codec;
    }

    protected override Task<IIpcChannel> ConnectCoreAsync(CancellationToken cancellationToken)
    {
        var process = Process.Start(_startInfo) ?? throw new InvalidOperationException($"无法启动运行时进程：{_startInfo.FileName}");
        _process = process;
        var combined = new ProcessStream(process.StandardInput.BaseStream, process.StandardOutput.BaseStream);
        return Task.FromResult<IIpcChannel>(new StreamIpcChannel(combined, _codec));
    }

    public override async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
        if (_process is not null)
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
            _process.Dispose();
            _process = null;
        }
    }

    private sealed class ProcessStream(Stream write, Stream read) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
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
