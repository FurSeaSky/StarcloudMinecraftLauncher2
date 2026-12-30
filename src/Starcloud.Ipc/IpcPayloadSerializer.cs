using System.Text.Json;
using Starcloud.Ipc.enums;
using Starcloud.Ipc.exception;

namespace Starcloud.Ipc;

public static class IpcPayloadSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public static string Serialize<T>(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return JsonSerializer.Serialize(value, JsonOptions);
    }

    public static T Deserialize<T>(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "IPC 消息缺少负载。");
        }

        try
        {
            var value = JsonSerializer.Deserialize<T>(payload, JsonOptions);
            if (value is null)
            {
                throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "IPC 消息负载反序列化为空。");
            }

            return value;
        }
        catch (JsonException ex)
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, $"IPC 消息负载 JSON 无效：{ex.Message}", ex);
        }
    }
}
