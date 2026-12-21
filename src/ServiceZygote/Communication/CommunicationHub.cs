using Starcloud.Plugin.Abstractions.Communication;

namespace ServiceZygote.Communication;

public sealed class CommunicationHub : ICommunicationHub, IServiceCallDispatcher
{
    private readonly List<RegisteredServiceOperation> _operations = [];
    private readonly object _gate = new();

    public IServiceCallDispatcher Dispatcher => this;

    public IReadOnlyList<RegisteredServiceOperation> Operations
    {
        get
        {
            lock (_gate)
            {
                return _operations.ToArray();
            }
        }
    }

    public void RegisterOperation(RegisteredServiceOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        lock (_gate)
        {
            _operations.RemoveAll(o =>
                string.Equals(o.Contract, operation.Contract, StringComparison.Ordinal)
                && string.Equals(o.Operation, operation.Operation, StringComparison.Ordinal)
                && string.Equals(o.PluginId, operation.PluginId, StringComparison.Ordinal));
            _operations.Add(operation);
        }
    }

    public void UnregisterByPlugin(string pluginId)
    {
        lock (_gate)
        {
            _operations.RemoveAll(o => string.Equals(o.PluginId, pluginId, StringComparison.Ordinal));
        }
    }

    public Task<ServiceCallResponse> CallAsync(ServiceCallRequest request, CancellationToken cancellationToken = default) =>
        DispatchAsync(request, cancellationToken);

    public async Task<ServiceCallResponse> DispatchAsync(ServiceCallRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        RegisteredServiceOperation? operation;
        lock (_gate)
        {
            operation = _operations.FirstOrDefault(o =>
                string.Equals(o.Contract, request.Contract, StringComparison.Ordinal)
                && string.Equals(o.Operation, request.Operation, StringComparison.Ordinal));
        }
        if (operation is null)
        {
            return new ServiceCallResponse(false, null, $"没有插件提供 {request.Contract}.{request.Operation}", "not_found");
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (request.Timeout > TimeSpan.Zero)
        {
            timeoutCts.CancelAfter(request.Timeout);
        }

        try
        {
            var result = await operation.Handler(request.Payload, timeoutCts.Token).ConfigureAwait(false);
            return new ServiceCallResponse(true, result, null);
        }
        catch (OperationCanceledException) when (request.Timeout > TimeSpan.Zero && !cancellationToken.IsCancellationRequested)
        {
            return new ServiceCallResponse(false, null, $"服务调用超时：{request.Contract}.{request.Operation}", "timeout");
        }
        catch (OperationCanceledException)
        {
            return new ServiceCallResponse(false, null, "服务调用已取消", "cancelled");
        }
        catch (Exception ex)
        {
            return new ServiceCallResponse(false, null, ex.Message, "error");
        }
    }
}

public sealed class JsonIpcMessageCodec(IpcLimits limits) : IIpcMessageCodec
{
    private readonly IpcLimits _limits = limits;

    public byte[] Encode(IpcMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message);
        if (bytes.Length > _limits.MaxMessageBytes)
        {
            throw new InvalidOperationException($"IPC 消息超过大小限制：{bytes.Length} > {_limits.MaxMessageBytes}");
        }
        return bytes;
    }

    public IpcMessage Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length > _limits.MaxMessageBytes)
        {
            throw new InvalidOperationException($"IPC 消息超过大小限制：{data.Length} > {_limits.MaxMessageBytes}");
        }
        var message = System.Text.Json.JsonSerializer.Deserialize<IpcMessage>(data)
            ?? throw new InvalidOperationException("IPC 消息为空");
        if (!string.Equals(message.ProtocolVersion, _limits.CurrentProtocolVersion, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"IPC 协议版本不匹配：{message.ProtocolVersion}（期望 {_limits.CurrentProtocolVersion}）");
        }
        return message;
    }
}
