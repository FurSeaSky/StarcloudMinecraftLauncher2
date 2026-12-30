using Starcloud.Ipc;
using Starcloud.Ipc.consts;
using Starcloud.Ipc.enums;
using Starcloud.Ipc.exception;
using Starcloud.Plugin.Abstractions.Ipc.dto;

namespace Starcloud.Plugin.Abstractions.Ipc;

public static class PluginIpcProtocol
{
    public const int Version = 1;
    public const string EndpointEnvironmentVariable = "STARCLOUD_PLUGIN_IPC_ENDPOINT";
    public const string AuthTokenEnvironmentVariable = "STARCLOUD_PLUGIN_IPC_TOKEN";
    public const string TransportEnvironmentVariable = "STARCLOUD_PLUGIN_IPC_TRANSPORT";
    public const string TransportSocket = "socket";
    public const string TransportSharedMemory = "shared-memory";
    public const string SourceZygote = "zygote";
    public const string TargetPlugin = "plugin";
    public const string HelloRequestType = "plugin.hello";
    public const string HelloResponseType = "plugin.ready";
    public const string ServiceCallRequestType = "plugin.serviceCall";
    public const string ServiceCallResponseType = "plugin.serviceCallResult";
    public const string EventType = "plugin.event";
    public const string ErrorType = "plugin.error";

    public static IpcEnvelope CreateHelloRequest(
        string pluginId,
        string correlationId,
        IReadOnlyList<PluginOperationDescriptor>? operations = null,
        string? authToken = null,
        string? transport = null) =>
        new(
            IpcProtocol.Version,
            HelloRequestType,
            correlationId,
            pluginId,
            SourceZygote,
            IpcPayloadSerializer.Serialize(new PluginHelloPayload(Version, pluginId, operations, authToken, transport)));

    public static PluginHelloPayload ReadHelloRequest(IpcEnvelope envelope)
    {
        EnsureType(envelope, HelloRequestType);
        var payload = IpcPayloadSerializer.Deserialize<PluginHelloPayload>(envelope.Payload);
        EnsureVersion(payload.ProtocolVersion);
        if (string.IsNullOrWhiteSpace(payload.PluginId))
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "插件 IPC 握手缺少插件标识。");
        }

        if (string.IsNullOrWhiteSpace(payload.AuthToken))
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "插件 IPC 握手缺少认证令牌。");
        }

        var transport = payload.Transport ?? TransportSocket;
        if (transport is not TransportSocket and not TransportSharedMemory)
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, $"插件 IPC 传输方式非法：{transport}。");
        }

        if (payload.Operations is not null)
        {
            foreach (var operation in payload.Operations)
            {
                if (operation is null ||
                    string.IsNullOrWhiteSpace(operation.Contract) ||
                    string.IsNullOrWhiteSpace(operation.Operation))
                {
                    throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "插件 IPC 握手包含无效的操作声明。");
                }
            }
        }

        return payload;
    }

    public static IpcEnvelope CreateHelloResponse(
        bool accepted,
        string? error,
        string? correlationId,
        string targetPlugin = TargetPlugin,
        string? sharedMemoryPath = null) =>
        new(
            IpcProtocol.Version,
            HelloResponseType,
            correlationId,
            SourceZygote,
            targetPlugin,
            IpcPayloadSerializer.Serialize(new PluginHelloAckPayload(Version, accepted, error, sharedMemoryPath)));

    public static PluginHelloAckPayload ReadHelloResponse(IpcEnvelope envelope, string? expectedCorrelationId)
    {
        EnsureType(envelope, HelloResponseType);
        EnsureCorrelation(envelope, expectedCorrelationId);
        var payload = IpcPayloadSerializer.Deserialize<PluginHelloAckPayload>(envelope.Payload);
        EnsureVersion(payload.ProtocolVersion);
        return payload;
    }

    public static IpcEnvelope CreateServiceCallRequest(
        string contract,
        string operation,
        string? payload,
        string correlationId,
        string source = SourceZygote,
        string target = TargetPlugin) =>
        new(
            IpcProtocol.Version,
            ServiceCallRequestType,
            correlationId,
            source,
            target,
            IpcPayloadSerializer.Serialize(new PluginServiceCallPayload(contract, operation, payload)));

    public static PluginServiceCallPayload ReadServiceCallRequest(IpcEnvelope envelope)
    {
        EnsureType(envelope, ServiceCallRequestType);
        var payload = IpcPayloadSerializer.Deserialize<PluginServiceCallPayload>(envelope.Payload);
        if (string.IsNullOrWhiteSpace(payload.Contract) || string.IsNullOrWhiteSpace(payload.Operation))
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "插件服务调用缺少契约或操作名。");
        }

        return payload;
    }

    public static IpcEnvelope CreateServiceCallResponse(
        PluginServiceCallResult result,
        string? correlationId,
        string source = SourceZygote,
        string target = TargetPlugin) =>
        new(
            IpcProtocol.Version,
            ServiceCallResponseType,
            correlationId,
            source,
            target,
            IpcPayloadSerializer.Serialize(result));

    public static PluginServiceCallResult ReadServiceCallResponse(IpcEnvelope envelope, string? expectedCorrelationId)
    {
        EnsureType(envelope, ServiceCallResponseType);
        EnsureCorrelation(envelope, expectedCorrelationId);
        return IpcPayloadSerializer.Deserialize<PluginServiceCallResult>(envelope.Payload);
    }

    public static IpcEnvelope CreateEvent(
        string topic,
        string? payload,
        string source = SourceZygote,
        string target = TargetPlugin) =>
        new(
            IpcProtocol.Version,
            EventType,
            null,
            source,
            target,
            IpcPayloadSerializer.Serialize(new PluginEventPayload(topic, payload)));

    public static PluginEventPayload ReadEvent(IpcEnvelope envelope)
    {
        EnsureType(envelope, EventType);
        var payload = IpcPayloadSerializer.Deserialize<PluginEventPayload>(envelope.Payload);
        if (string.IsNullOrWhiteSpace(payload.Topic))
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "插件事件缺少主题。");
        }

        return payload;
    }

    public static IpcEnvelope CreateError(
        IpcErrorPayload error,
        string? correlationId,
        string target = TargetPlugin) =>
        new(
            IpcProtocol.Version,
            ErrorType,
            correlationId,
            SourceZygote,
            target,
            IpcPayloadSerializer.Serialize(error));

    private static void EnsureType(IpcEnvelope envelope, string expectedType)
    {
        if (!string.Equals(envelope.Type, expectedType, StringComparison.Ordinal))
        {
            throw new IpcProtocolException(
                IpcErrorCode.UnknownMessageType,
                $"插件 IPC 消息类型不匹配：期望 {expectedType}，实际 {envelope.Type}。");
        }
    }

    private static void EnsureVersion(int actualVersion)
    {
        if (actualVersion != Version)
        {
            throw new IpcProtocolException(
                IpcErrorCode.ProtocolMismatch,
                $"插件 IPC 协议版本不匹配：期望 {Version}，实际 {actualVersion}。");
        }
    }

    private static void EnsureCorrelation(IpcEnvelope envelope, string? expectedCorrelationId)
    {
        if (expectedCorrelationId is not null &&
            !string.Equals(envelope.CorrelationId, expectedCorrelationId, StringComparison.Ordinal))
        {
            throw new IpcProtocolException(
                IpcErrorCode.InvalidMessage,
                $"插件 IPC 响应关联 ID 不匹配：期望 {expectedCorrelationId}，实际 {envelope.CorrelationId ?? "<null>"}。");
        }
    }
}
