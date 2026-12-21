using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Starcloud.Frontend.Abstractions.Ipc;

public sealed class JsonFrontendMessageCodec : IFrontendMessageCodec
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public byte[] Encode(FrontendMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
        if (bytes.Length > FrontendIpcProtocol.MaxMessageBytes)
        {
            throw new InvalidOperationException($"前端 IPC 消息超过大小限制：{bytes.Length} > {FrontendIpcProtocol.MaxMessageBytes}");
        }
        return bytes;
    }

    public FrontendMessage Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length > FrontendIpcProtocol.MaxMessageBytes)
        {
            throw new InvalidOperationException($"前端 IPC 消息超过大小限制：{data.Length} > {FrontendIpcProtocol.MaxMessageBytes}");
        }
        var message = JsonSerializer.Deserialize<FrontendMessage>(data, JsonOptions)
            ?? throw new InvalidOperationException("前端 IPC 消息为空");
        if (!string.Equals(message.ProtocolVersion, FrontendIpcProtocol.Version, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"前端 IPC 协议版本不匹配：{message.ProtocolVersion}（期望 {FrontendIpcProtocol.Version}）");
        }
        return message;
    }
}

/// <summary>Length-prefixed JSON frames over a duplex stream (UI plugin <-> UI Host stdio).</summary>
public sealed class StreamFrontendChannel : IFrontendChannel
{
    private readonly Stream _stream;
    private readonly IFrontendMessageCodec _codec;
    private readonly bool _ownsStream;
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public StreamFrontendChannel(Stream stream, IFrontendMessageCodec? codec = null, bool ownsStream = true)
    {
        _stream = stream;
        _codec = codec ?? new JsonFrontendMessageCodec();
        _ownsStream = ownsStream;
    }

    public async Task SendAsync(FrontendMessage message, CancellationToken cancellationToken = default)
    {
        var bytes = _codec.Encode(message);
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var frame = new byte[4 + bytes.Length];
            BitConverter.TryWriteBytes(frame.AsSpan(0, 4), bytes.Length);
            bytes.CopyTo(frame, 4);
            await _stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
            await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    public async IAsyncEnumerable<FrontendMessage> ReadAllAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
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

    private async Task<FrontendMessage?> ReadOneAsync(CancellationToken cancellationToken)
    {
        var header = new byte[4];
        if (await ReadExactAsync(header, cancellationToken).ConfigureAwait(false) == 0)
        {
            return null;
        }
        var length = BitConverter.ToInt32(header, 0);
        if (length <= 0 || length > FrontendIpcProtocol.MaxMessageBytes)
        {
            throw new InvalidDataException($"前端 IPC 帧长度非法：{length}");
        }
        var payload = new byte[length];
        if (await ReadExactAsync(payload, cancellationToken).ConfigureAwait(false) < length)
        {
            throw new EndOfStreamException("前端 IPC 帧体不完整");
        }
        return _codec.Decode(payload);
    }

    private async Task<int> ReadExactAsync(byte[] buffer, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await _stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), cancellationToken).ConfigureAwait(false);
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
        if (_ownsStream)
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
        }
    }
}

public static class FrontendPayloads
{
    public static JsonElement ToElement<T>(T value) => JsonSerializer.SerializeToElement(value);

    public static T? FromElement<T>(JsonElement? payload) =>
        payload is { } element ? element.Deserialize<T>() : default;
}
