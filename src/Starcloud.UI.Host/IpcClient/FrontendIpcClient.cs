using System.Collections.Concurrent;
using System.Text.Json;
using Avalonia.Threading;
using Starcloud.Frontend.Abstractions.Ipc;

namespace Starcloud.UI.Host.IpcClient;

// TODO(frontend): 页面数据尚未改为通过此客户端请求 Zygote，当前仅完成 IPC 通道握手与事件接收。
public sealed class FrontendIpcClient : IFrontendClient, IAsyncDisposable
{
    public sealed record HandshakeInfo(string Protocol, string? PluginId);

    private readonly IFrontendChannel _channel;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<FrontendMessage>> _pending = new(StringComparer.Ordinal);
    private CancellationTokenSource? _readCts;
    private Task? _readTask;

    public FrontendIpcClient(Stream input, Stream output)
        : this(new StreamFrontendChannel(new HostDuplexStream(output, input)))
    {
    }

    public FrontendIpcClient(IFrontendChannel channel)
    {
        _channel = channel;
    }

    public event Action<FrontendEventMessage>? EventReceived;

    public HandshakeInfo? Handshake { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        _readCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _readTask = ReadLoopAsync(_readCts.Token);
        return Task.CompletedTask;
    }

    public async Task<HandshakeInfo> HandshakeAsync(CancellationToken cancellationToken = default)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        var completion = new TaskCompletionSource<FrontendMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[correlationId] = completion;
        try
        {
            await _channel.SendAsync(new FrontendMessage(
                FrontendIpcProtocol.MessageHello,
                FrontendIpcProtocol.Version,
                FrontendIpcProtocol.HostSource,
                null,
                correlationId,
                null), cancellationToken).ConfigureAwait(false);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));
            var message = await completion.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
            if (message.Payload is not { } payload || payload.ValueKind != JsonValueKind.Object
                || !payload.TryGetProperty("protocol", out var protocol) || protocol.ValueKind != JsonValueKind.String)
            {
                throw new InvalidOperationException("前端 IPC 握手响应无效");
            }
            var pluginId = payload.TryGetProperty("pluginId", out var plugin) && plugin.ValueKind == JsonValueKind.String
                ? plugin.GetString()
                : null;
            Handshake = new HandshakeInfo(protocol.GetString()!, pluginId);
            return Handshake;
        }
        finally
        {
            _pending.TryRemove(correlationId, out _);
        }
    }

    public async Task<FrontendResponse> CallAsync(FrontendRequest request, CancellationToken cancellationToken = default)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        var completion = new TaskCompletionSource<FrontendMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[correlationId] = completion;
        try
        {
            var message = new FrontendMessage(
                FrontendIpcProtocol.MessageRequest,
                FrontendIpcProtocol.Version,
                FrontendIpcProtocol.HostSource,
                null,
                correlationId,
                FrontendPayloads.ToElement(request));
            await _channel.SendAsync(message, cancellationToken).ConfigureAwait(false);

            var timeout = request.Timeout > TimeSpan.Zero ? request.Timeout : TimeSpan.FromSeconds(30);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);
            try
            {
                var responseMessage = await completion.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
                return FrontendPayloads.FromElement<FrontendResponse>(responseMessage.Payload)
                    ?? new FrontendResponse(false, null, "前端 IPC 响应为空", "invalid_response");
            }
            catch (TimeoutException)
            {
                return new FrontendResponse(false, null, $"前端请求超时：{request.Contract}.{request.Operation}", "timeout");
            }
        }
        catch (OperationCanceledException)
        {
            return new FrontendResponse(false, null, "前端请求已取消", "cancelled");
        }
        catch (Exception error)
        {
            return new FrontendResponse(false, null, $"前端 IPC 发送失败：{error.Message}", "send_failed");
        }
        finally
        {
            _pending.TryRemove(correlationId, out _);
        }
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var message in _channel.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                if (message.Type == FrontendIpcProtocol.MessageResponse && message.CorrelationId is { Length: > 0 } id
                    && _pending.TryRemove(id, out var completion))
                {
                    completion.TrySetResult(message);
                }
                else if (message.Type == FrontendIpcProtocol.MessageEvent)
                {
                    var evt = FrontendPayloads.FromElement<FrontendEventMessage>(message.Payload);
                    if (evt is null) continue;
                    if (Dispatcher.UIThread.CheckAccess()) EventReceived?.Invoke(evt);
                    else Dispatcher.UIThread.Post(() => EventReceived?.Invoke(evt));
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.TraceError($"Frontend IPC 读取失败：{error.Message}");
            FailPending($"前端 IPC 通道已断开：{error.Message}");
        }
    }

    private void FailPending(string error)
    {
        foreach (var key in _pending.Keys)
        {
            if (_pending.TryRemove(key, out var completion))
                completion.TrySetResult(new FrontendMessage(
                    FrontendIpcProtocol.MessageResponse,
                    FrontendIpcProtocol.Version,
                    FrontendIpcProtocol.HostSource,
                    null,
                    key,
                    FrontendPayloads.ToElement(new FrontendResponse(false, null, error, "channel_closed"))));
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_readCts is not null) await _readCts.CancelAsync().ConfigureAwait(false);
        if (_readTask is not null)
        {
            try { await _readTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        FailPending("前端 IPC 客户端已关闭");
        _readCts?.Dispose();
        await _channel.DisposeAsync().ConfigureAwait(false);
    }

    private sealed class HostDuplexStream(Stream write, Stream read) : Stream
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
