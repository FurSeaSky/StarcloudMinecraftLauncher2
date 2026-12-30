using System.Buffers.Binary;
using System.Net.Sockets;
using Starcloud.Ipc.consts;
using Starcloud.Ipc.enums;
using Starcloud.Ipc.exception;

namespace Starcloud.Ipc;

public sealed class IpcSocketConnection : IIpcConnection
{
    private readonly Socket _socket;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private int _disposed;

    internal IpcSocketConnection(Socket socket)
    {
        _socket = socket;
    }

    public async ValueTask SendAsync(IpcEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        var payload = IpcMessageCodec.Encode(envelope);
        var frame = new byte[4 + payload.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, 4), payload.Length);
        payload.CopyTo(frame.AsSpan(4));

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await SendAllAsync(frame, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task<IpcEnvelope?> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        var lengthBytes = new byte[4];
        var hasFrame = await ReceiveExactAsync(lengthBytes, allowCleanClose: true, cancellationToken).ConfigureAwait(false);
        if (!hasFrame)
        {
            return null;
        }

        var length = BinaryPrimitives.ReadInt32BigEndian(lengthBytes);
        if (length <= 0)
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, $"IPC 帧长度无效：{length}。");
        }

        if (length > IpcProtocol.MaxMessageBytes)
        {
            throw new IpcProtocolException(
                IpcErrorCode.MessageTooLarge,
                $"IPC 帧长度 {length} 超过上限 {IpcProtocol.MaxMessageBytes}。");
        }

        var payload = new byte[length];
        await ReceiveExactAsync(payload, allowCleanClose: false, cancellationToken).ConfigureAwait(false);
        return IpcMessageCodec.Decode(payload);
    }

    private async Task SendAllAsync(byte[] data, CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < data.Length)
        {
            int sent;
            try
            {
                sent = await _socket.SendAsync(data.AsMemory(offset), SocketFlags.None, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (SocketException ex)
            {
                throw new IpcTransportException($"IPC 发送失败：{ex.Message}", ex);
            }
            catch (ObjectDisposedException ex)
            {
                throw new IpcConnectionClosedException("IPC 连接已关闭。", ex);
            }

            if (sent <= 0)
            {
                throw new IpcConnectionClosedException("IPC 连接在发送过程中关闭。");
            }

            offset += sent;
        }
    }

    private async Task<bool> ReceiveExactAsync(byte[] buffer, bool allowCleanClose, CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            int received;
            try
            {
                received = await _socket.ReceiveAsync(buffer.AsMemory(offset), SocketFlags.None, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (SocketException ex)
            {
                throw new IpcTransportException($"IPC 接收失败：{ex.Message}", ex);
            }
            catch (ObjectDisposedException ex)
            {
                throw new IpcConnectionClosedException("IPC 连接已关闭。", ex);
            }

            if (received == 0)
            {
                if (allowCleanClose && offset == 0)
                {
                    return false;
                }

                throw new IpcConnectionClosedException("对端在 IPC 帧中途关闭连接。");
            }

            offset += received;
        }

        return true;
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        _socket.Dispose();
        _sendLock.Dispose();
        return ValueTask.CompletedTask;
    }
}
