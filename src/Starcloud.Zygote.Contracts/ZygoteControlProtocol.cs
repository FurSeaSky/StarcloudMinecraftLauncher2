using Starcloud.Ipc;
using Starcloud.Ipc.consts;
using Starcloud.Ipc.enums;
using Starcloud.Ipc.exception;
using Starcloud.Zygote.Contracts.consts;
using Starcloud.Zygote.Contracts.dto;

namespace Starcloud.Zygote.Contracts;

public static class ZygoteControlProtocol
{
    public static IpcEnvelope CreateHelloRequest(int kernelPid, string correlationId) =>
        new(
            IpcProtocol.Version,
            ZygoteProcessProtocol.HelloRequestType,
            correlationId,
            ZygoteProcessProtocol.KernelSource,
            ZygoteProcessProtocol.ZygoteSource,
            IpcPayloadSerializer.Serialize(new ZygoteHelloPayload(ZygoteProcessProtocol.Version, kernelPid)));

    public static ZygoteHelloPayload ReadHelloRequest(IpcEnvelope envelope)
    {
        EnsureType(envelope, ZygoteProcessProtocol.HelloRequestType);
        var payload = IpcPayloadSerializer.Deserialize<ZygoteHelloPayload>(envelope.Payload);
        if (payload.ProtocolVersion != ZygoteProcessProtocol.Version)
        {
            throw new IpcProtocolException(
                IpcErrorCode.ProtocolMismatch,
                $"Zygote 协议版本不匹配：期望 {ZygoteProcessProtocol.Version}，实际 {payload.ProtocolVersion}。");
        }

        if (payload.ProcessId <= 0)
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, $"IPC hello 携带无效进程号：{payload.ProcessId}。");
        }

        return payload;
    }

    public static IpcEnvelope CreateHelloResponse(int zygotePid, string dataRoot, string? correlationId) =>
        new(
            IpcProtocol.Version,
            ZygoteProcessProtocol.HelloResponseType,
            correlationId,
            ZygoteProcessProtocol.ZygoteSource,
            ZygoteProcessProtocol.KernelSource,
            IpcPayloadSerializer.Serialize(new ZygoteHelloPayload(ZygoteProcessProtocol.Version, zygotePid, dataRoot)));

    public static ZygoteHelloPayload ReadHelloResponse(IpcEnvelope envelope, string? expectedCorrelationId)
    {
        EnsureType(envelope, ZygoteProcessProtocol.HelloResponseType);
        EnsureCorrelation(envelope, expectedCorrelationId);
        var payload = IpcPayloadSerializer.Deserialize<ZygoteHelloPayload>(envelope.Payload);
        if (payload.ProtocolVersion != ZygoteProcessProtocol.Version)
        {
            throw new IpcProtocolException(
                IpcErrorCode.ProtocolMismatch,
                $"Zygote 协议版本不匹配：期望 {ZygoteProcessProtocol.Version}，实际 {payload.ProtocolVersion}。");
        }

        if (payload.ProcessId <= 0)
        {
            throw new IpcProtocolException(IpcErrorCode.InvalidMessage, $"IPC hello 响应携带无效进程号：{payload.ProcessId}。");
        }

        return payload;
    }

    public static IpcEnvelope CreateShutdownRequest(string correlationId) =>
        new(
            IpcProtocol.Version,
            ZygoteProcessProtocol.ShutdownRequestType,
            correlationId,
            ZygoteProcessProtocol.KernelSource,
            ZygoteProcessProtocol.ZygoteSource,
            IpcPayloadSerializer.Serialize(new ZygoteShutdownPayload(true)));

    public static IpcEnvelope CreateShutdownResponse(bool accepted, string? error, string? correlationId) =>
        new(
            IpcProtocol.Version,
            ZygoteProcessProtocol.ShutdownResponseType,
            correlationId,
            ZygoteProcessProtocol.ZygoteSource,
            ZygoteProcessProtocol.KernelSource,
            IpcPayloadSerializer.Serialize(new ZygoteShutdownPayload(accepted, error)));

    public static ZygoteShutdownPayload ReadShutdownResponse(IpcEnvelope envelope, string? expectedCorrelationId)
    {
        EnsureType(envelope, ZygoteProcessProtocol.ShutdownResponseType);
        EnsureCorrelation(envelope, expectedCorrelationId);
        var payload = IpcPayloadSerializer.Deserialize<ZygoteShutdownPayload>(envelope.Payload);
        if (!payload.Accepted)
        {
            throw new IpcProtocolException(
                IpcErrorCode.HandlerFailed,
                string.IsNullOrWhiteSpace(payload.Error) ? "Zygote 拒绝关闭请求。" : payload.Error!);
        }

        return payload;
    }

    private static void EnsureType(IpcEnvelope envelope, string expectedType)
    {
        if (!string.Equals(envelope.Type, expectedType, StringComparison.Ordinal))
        {
            throw new IpcProtocolException(
                IpcErrorCode.UnknownMessageType,
                $"IPC 消息类型不匹配：期望 {expectedType}，实际 {envelope.Type}。");
        }
    }

    private static void EnsureCorrelation(IpcEnvelope envelope, string? expectedCorrelationId)
    {
        if (expectedCorrelationId is not null &&
            !string.Equals(envelope.CorrelationId, expectedCorrelationId, StringComparison.Ordinal))
        {
            throw new IpcProtocolException(
                IpcErrorCode.InvalidMessage,
                $"IPC 响应关联 ID 不匹配：期望 {expectedCorrelationId}，实际 {envelope.CorrelationId ?? "<null>"}。");
        }
    }
}
