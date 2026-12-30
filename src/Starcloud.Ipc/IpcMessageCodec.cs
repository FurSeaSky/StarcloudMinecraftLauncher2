using System.Text.Json;
using Starcloud.Ipc.consts;
using Starcloud.Ipc.enums;
using Starcloud.Ipc.exception;

namespace Starcloud.Ipc;

public static class IpcMessageCodec
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public static byte[] Encode(IpcEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        if (envelope.ProtocolVersion != IpcProtocol.Version)
        {
            throw new IpcProtocolException(
                IpcErrorCode.ProtocolMismatch,
                $"IPC 协议版本不匹配：期望 {IpcProtocol.Version}，实际 {envelope.ProtocolVersion}。");
        }

        if (string.IsNullOrWhiteSpace(envelope.Type))
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "IPC 消息缺少类型。");
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
        if (bytes.Length > IpcProtocol.MaxMessageBytes)
        {
            throw new IpcProtocolException(
                IpcErrorCode.MessageTooLarge,
                $"IPC 消息体大小 {bytes.Length} 超过上限 {IpcProtocol.MaxMessageBytes}。");
        }

        return bytes;
    }

    public static IpcEnvelope Decode(ReadOnlySpan<byte> payload)
    {
        if (payload.Length == 0)
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "IPC 消息体为空。");
        }

        if (payload.Length > IpcProtocol.MaxMessageBytes)
        {
            throw new IpcProtocolException(
                IpcErrorCode.MessageTooLarge,
                $"IPC 消息体大小 {payload.Length} 超过上限 {IpcProtocol.MaxMessageBytes}。");
        }

        IpcEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<IpcEnvelope>(payload, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, $"IPC 消息 JSON 无效：{ex.Message}", ex);
        }

        if (envelope is null)
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "IPC 消息反序列化为空。");
        }

        if (envelope.ProtocolVersion != IpcProtocol.Version)
        {
            throw new IpcProtocolException(
                IpcErrorCode.ProtocolMismatch,
                $"IPC 协议版本不匹配：期望 {IpcProtocol.Version}，实际 {envelope.ProtocolVersion}。");
        }

        if (string.IsNullOrWhiteSpace(envelope.Type))
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "IPC 消息缺少类型。");
        }

        return envelope;
    }
}
