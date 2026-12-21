using System.Text.Json;
using Starcloud.Frontend.Abstractions.Ipc;
using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.UI.Ipc;

namespace Starcloud.Frontend.Tests;

public sealed class FrontendIpcTests
{
    [Fact]
    public void Codec_roundtrips_message_and_rejects_wrong_protocol()
    {
        var codec = new JsonFrontendMessageCodec();
        var message = new FrontendMessage(FrontendIpcProtocol.MessageRequest, FrontendIpcProtocol.Version, "ui-host", "ui-plugin", "c1",
            FrontendPayloads.ToElement(new FrontendRequest("c", "o", null, TimeSpan.Zero)));
        var decoded = codec.Decode(codec.Encode(message));
        Assert.Equal(message.Type, decoded.Type);
        Assert.Equal("c1", decoded.CorrelationId);

        var bad = new FrontendMessage("request", "2", "ui-host", null, null, null);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(bad);
        Assert.Throws<InvalidOperationException>(() => codec.Decode(bytes));
    }

    [Fact]
    public async Task StreamChannel_roundtrips_frames()
    {
        var stream = new MemoryStream();
        var channel = new StreamFrontendChannel(stream, ownsStream: false);
        var message = new FrontendMessage("hello", "1", "ui-host", null, null, null);
        await channel.SendAsync(message);
        stream.Position = 0;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await using var enumerator = new StreamFrontendChannel(stream, ownsStream: false).ReadAllAsync(cts.Token).GetAsyncEnumerator(cts.Token);
        Assert.True(await enumerator.MoveNextAsync());
        Assert.Equal("hello", enumerator.Current.Type);
    }

    [Fact]
    public async Task Bridge_forwards_request_to_zygote_and_returns_response()
    {
        var hub = new RecordingCaller();
        var bridge = new FrontendIpcBridge("starcloud.ui", hub);
        var request = new FrontendRequest("starcloud.core", "ping", FrontendPayloads.ToElement(new { value = 1 }), TimeSpan.FromSeconds(1));
        var message = new FrontendMessage("request", "1", "ui-host", "starcloud.ui", "corr-1", FrontendPayloads.ToElement(request));
        var response = await bridge.HandleAsync(message);
        Assert.Equal("response", response.Type);
        Assert.Equal("corr-1", response.CorrelationId);
        Assert.Equal("starcloud.ui", hub.Last?.CallerPluginId);
        Assert.Equal("starcloud.core", hub.Last?.Contract);
        Assert.Equal("ping", hub.Last?.Operation);
    }

    [Fact]
    public async Task Bridge_hello_echoes_protocol()
    {
        var bridge = new FrontendIpcBridge("starcloud.ui", new RecordingCaller());
        var message = new FrontendMessage("hello", "1", "ui-host", null, null, null);
        var response = await bridge.HandleAsync(message);
        Assert.Equal("response", response.Type);
        Assert.Equal("1", response.Payload?.GetProperty("protocol").GetString());
    }

    [Fact]
    public async Task ForwardEvent_sends_event_frame_to_attached_channel()
    {
        var bridge = new FrontendIpcBridge("starcloud.ui", new RecordingCaller());
        var channel = new RecordingChannel();
        bridge.Attach(channel);
        await bridge.ForwardEventAsync(new FrontendEventMessage("e1", "1", "zygote", DateTimeOffset.UnixEpoch, FrontendPayloads.ToElement(new { x = 1 })));
        var sent = Assert.Single(channel.Sent);
        Assert.Equal("event", sent.Type);
    }

    private sealed class RecordingCaller : IServiceCaller
    {
        public ServiceCallRequest? Last { get; private set; }

        public Task<ServiceCallResponse> CallAsync(ServiceCallRequest request, CancellationToken cancellationToken = default)
        {
            Last = request;
            return Task.FromResult(new ServiceCallResponse(true, FrontendPayloads.ToElement(new { ok = true }), null));
        }
    }

    private sealed class RecordingChannel : IFrontendChannel
    {
        public List<FrontendMessage> Sent { get; } = [];

        public Task SendAsync(FrontendMessage message, CancellationToken cancellationToken = default)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }

        public async IAsyncEnumerable<FrontendMessage> ReadAllAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
