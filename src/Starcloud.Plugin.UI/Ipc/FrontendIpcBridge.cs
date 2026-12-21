using System.Text.Json;
using Starcloud.Frontend.Abstractions.Ipc;
using Starcloud.Plugin.Abstractions.Communication;

namespace Starcloud.Plugin.UI.Ipc;

/// <summary>Bridges UI Host IPC frames to the Zygote communication hub and back.</summary>
public sealed class FrontendIpcBridge
{
    private readonly string _pluginId;
    private readonly IServiceCaller _caller;
    private IFrontendChannel? _channel;

    public FrontendIpcBridge(string pluginId, IServiceCaller caller)
    {
        _pluginId = pluginId;
        _caller = caller;
    }

    public void Attach(IFrontendChannel channel) => _channel = channel;

    public void Detach(IFrontendChannel channel)
    {
        if (ReferenceEquals(_channel, channel))
        {
            _channel = null;
        }
    }

    public async Task<FrontendMessage> HandleAsync(FrontendMessage message, CancellationToken cancellationToken = default)
    {
        switch (message.Type)
        {
            case FrontendIpcProtocol.MessageHello:
                return new FrontendMessage(FrontendIpcProtocol.MessageResponse, FrontendIpcProtocol.Version, _pluginId, message.Source, message.CorrelationId,
                    FrontendPayloads.ToElement(new { protocol = FrontendIpcProtocol.Version, pluginId = _pluginId }));
            case FrontendIpcProtocol.MessageRequest:
                return await HandleRequestAsync(message, cancellationToken).ConfigureAwait(false);
            default:
                return new FrontendMessage(FrontendIpcProtocol.MessageResponse, FrontendIpcProtocol.Version, _pluginId, message.Source, message.CorrelationId,
                    FrontendPayloads.ToElement(new FrontendResponse(false, null, $"未知的前端消息类型：{message.Type}", "invalid_message")));
        }
    }

    private async Task<FrontendMessage> HandleRequestAsync(FrontendMessage message, CancellationToken cancellationToken)
    {
        var request = FrontendPayloads.FromElement<FrontendRequest>(message.Payload);
        FrontendResponse response;
        if (request is null || string.IsNullOrWhiteSpace(request.Contract) || string.IsNullOrWhiteSpace(request.Operation))
        {
            response = new FrontendResponse(false, null, "前端请求缺少 contract 或 operation", "invalid_request");
        }
        else
        {
            var call = new ServiceCallRequest(request.Contract, request.Operation, _pluginId, request.Payload, request.Timeout);
            var result = await _caller.CallAsync(call, cancellationToken).ConfigureAwait(false);
            response = new FrontendResponse(result.Success, result.Result, result.Error, result.ErrorCode);
        }
        return new FrontendMessage(FrontendIpcProtocol.MessageResponse, FrontendIpcProtocol.Version, _pluginId, message.Source, message.CorrelationId,
            FrontendPayloads.ToElement(response));
    }

    public async Task ForwardEventAsync(FrontendEventMessage evt, CancellationToken cancellationToken = default)
    {
        var channel = _channel;
        if (channel is null)
        {
            return;
        }
        await channel.SendAsync(new FrontendMessage(FrontendIpcProtocol.MessageEvent, FrontendIpcProtocol.Version, _pluginId, FrontendIpcProtocol.HostSource, null,
            FrontendPayloads.ToElement(evt)), cancellationToken).ConfigureAwait(false);
    }
}
