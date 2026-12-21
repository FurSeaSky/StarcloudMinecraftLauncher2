using Starcloud.Plugin.Abstractions.Communication;

namespace ServiceZygote.Communication;

public sealed class StreamIpcChannel(Stream stream, IIpcMessageCodec codec, bool ownsStream = true) : IIpcChannel
{
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public async Task SendAsync(IpcMessage message, CancellationToken cancellationToken = default)
    {
        var bytes = codec.Encode(message);
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var frame = new byte[4 + bytes.Length];
            BitConverter.TryWriteBytes(frame.AsSpan(0, 4), bytes.Length);
            bytes.CopyTo(frame, 4);
            await stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    public async IAsyncEnumerable<IpcMessage> ReadAllAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var message = await ReadOneAsync(cancellationToken).ConfigureAwait(false);
            if (message is null)
            {
                yield break;
            }
            yield return message;
        }
    }

    private async Task<IpcMessage?> ReadOneAsync(CancellationToken cancellationToken)
    {
        var header = new byte[4];
        var headerRead = await ReadExactAsync(header, cancellationToken).ConfigureAwait(false);
        if (headerRead == 0)
        {
            return null;
        }
        if (headerRead < 4)
        {
            throw new EndOfStreamException("IPC 帧头不完整");
        }

        var length = BitConverter.ToInt32(header, 0);
        if (length <= 0)
        {
            throw new InvalidDataException($"IPC 帧长度非法：{length}");
        }

        var payload = new byte[length];
        if (await ReadExactAsync(payload, cancellationToken).ConfigureAwait(false) < length)
        {
            throw new EndOfStreamException("IPC 帧体不完整");
        }
        return codec.Decode(payload);
    }

    private async Task<int> ReadExactAsync(byte[] buffer, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }
            total += read;
        }
        return total;
    }

    public async ValueTask DisposeAsync()
    {
        _writeGate.Dispose();
        if (ownsStream)
        {
            await stream.DisposeAsync().ConfigureAwait(false);
        }
    }
}
