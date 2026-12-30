using Starcloud.Ipc;
using Starcloud.Ipc.consts;
using Starcloud.Plugin.Abstractions.Ipc;
using Starcloud.Plugin.Abstractions.Ipc.dto;
using Starcloud.Zygote.Communication;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class PluginIpcReliabilityTests
{
    private const string Token = "test-token";

    [Fact]
    public async Task Hub_RejectsHelloWithInvalidAuthToken()
    {
        var logger = new ZygoteTestLogger();
        await using var hub = new CommunicationHub(logger, Token);
        var path = IpcSocketPath.CreateTemporary("starcloud-auth");
        await using var server = new IpcSocketServer(path);
        var acceptTask = server.AcceptAsync();
        var hubTask = Task.Run(async () =>
        {
            var serverConn = await acceptTask;
            await hub.HandlePluginConnectionAsync(serverConn, CancellationToken.None);
        });

        await using var client = await IpcSocketClient.ConnectAsync(path);
        await client.SendAsync(
            PluginIpcProtocol.CreateHelloRequest(
                "remote-plugin",
                "hello-1",
                authToken: "wrong-token"));
        var response = await client.ReceiveAsync();
        Assert.NotNull(response);
        var ack = PluginIpcProtocol.ReadHelloResponse(response!, "hello-1");
        Assert.False(ack.Accepted);
        Assert.Contains("认证失败", ack.Error);

        await hubTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(hub.GetRemotePluginIds());
    }

    [Fact]
    public async Task Hub_ReclaimsPendingCallAfterReconnectWithIdempotentRetry()
    {
        var logger = new ZygoteTestLogger();
        await using var hub = new CommunicationHub(logger, Token);
        var path = IpcSocketPath.CreateTemporary("starcloud-reconnect");
        await using var server = new IpcSocketServer(path);

        async Task<(IpcSocketConnection Connection, Task HandlerTask)> ConnectPluginAsync()
        {
            Task<IpcSocketConnection> acceptTask = server.AcceptAsync();
            var handlerTask = Task.Run(async () =>
            {
                var serverConnection = await acceptTask;
                await hub.HandlePluginConnectionAsync(serverConnection, CancellationToken.None);
            });
            var client = await IpcSocketClient.ConnectAsync(path);
            await client.SendAsync(PluginIpcProtocol.CreateHelloRequest(
                "remote-plugin",
                Guid.NewGuid().ToString("N"),
                operations: new[] { new PluginOperationDescriptor("calc", "sum", Idempotent: true) },
                authToken: Token));
            var ackEnvelope = await client.ReceiveAsync();
            Assert.NotNull(ackEnvelope);
            Assert.True(PluginIpcProtocol.ReadHelloResponse(ackEnvelope!, ackEnvelope!.CorrelationId).Accepted);
            return (client, handlerTask);
        }

        var (firstConnection, firstHandler) = await ConnectPluginAsync();
        var callTask = hub.CallAsync(
            "caller-plugin",
            "calc",
            "sum",
            "1+2",
            retryOnReconnect: true,
            CancellationToken.None);

        var firstRequest = await firstConnection.ReceiveAsync();
        Assert.NotNull(firstRequest);
        var firstPayload = PluginIpcProtocol.ReadServiceCallRequest(firstRequest!);
        Assert.Equal("calc", firstPayload.Contract);
        Assert.Equal("1+2", firstPayload.Payload);
        var firstCorrelationId = firstRequest!.CorrelationId;

        await firstConnection.DisposeAsync();
        await firstHandler.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(50);

        var (secondConnection, secondHandler) = await ConnectPluginAsync();
        var retriedRequest = await secondConnection.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(retriedRequest);
        var retriedPayload = PluginIpcProtocol.ReadServiceCallRequest(retriedRequest!);
        Assert.Equal("calc", retriedPayload.Contract);
        Assert.NotEqual(firstCorrelationId, retriedRequest!.CorrelationId);

        await secondConnection.SendAsync(PluginIpcProtocol.CreateServiceCallResponse(
            new PluginServiceCallResult(true, "3"),
            retriedRequest.CorrelationId));

        var result = await callTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(result.Success);
        Assert.Equal("3", result.Result);

        await secondConnection.DisposeAsync();
        await secondHandler.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Hub_UsesSharedMemoryChannelWhenPluginRequestsIt()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-smem-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var logger = new ZygoteTestLogger();
        await using var hub = new CommunicationHub(logger, Token, root);
        hub.RegisterOperation("local-plugin", "greeting", "hello", (payload, _) => Task.FromResult<string?>("hello " + payload));

        var path = IpcSocketPath.CreateTemporary("starcloud-smem-negotiate");
        await using var server = new IpcSocketServer(path);
        var acceptTask = server.AcceptAsync();
        var handlerTask = Task.Run(async () =>
        {
            var serverConnection = await acceptTask;
            await hub.HandlePluginConnectionAsync(serverConnection, CancellationToken.None);
        });

        await using var socketClient = await IpcSocketClient.ConnectAsync(path);
        await socketClient.SendAsync(PluginIpcProtocol.CreateHelloRequest(
            "remote-plugin",
            "hello-smem",
            operations: Array.Empty<PluginOperationDescriptor>(),
            authToken: Token,
            transport: PluginIpcProtocol.TransportSharedMemory));

        var ackEnvelope = await socketClient.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(ackEnvelope);
        var ack = PluginIpcProtocol.ReadHelloResponse(ackEnvelope!, "hello-smem");
        Assert.True(ack.Accepted);
        Assert.False(string.IsNullOrWhiteSpace(ack.SharedMemoryPath));
        Assert.True(File.Exists(ack.SharedMemoryPath));

        await using var sharedMemoryClient = await SharedMemoryIpcConnection.ConnectAsync(ack.SharedMemoryPath!);
        var callEnvelope = PluginIpcProtocol.CreateServiceCallRequest(
            "greeting",
            "hello",
            "world",
            "call-1",
            "remote-plugin",
            "local-plugin");
        await sharedMemoryClient.SendAsync(callEnvelope);
        var responseEnvelope = await sharedMemoryClient.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(responseEnvelope);
        var result = PluginIpcProtocol.ReadServiceCallResponse(responseEnvelope!, "call-1");
        Assert.True(result.Success);
        Assert.Equal("hello world", result.Result);

        await sharedMemoryClient.DisposeAsync();
        await socketClient.DisposeAsync();
        await handlerTask.WaitAsync(TimeSpan.FromSeconds(10));
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task SharedMemoryConnection_RoundTripsEnvelopeInBothDirections()
    {
        var path = Path.Combine(Path.GetTempPath(), "starcloud-smem-conn-" + Guid.NewGuid().ToString("N") + ".smem");
        await using var server = SharedMemoryIpcConnection.CreateServer(path);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path);

        await client.SendAsync(new IpcEnvelope(IpcProtocol.Version, "ping", "c1", Payload: "{}"));
        var fromClient = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(fromClient);
        Assert.Equal("ping", fromClient!.Type);
        Assert.Equal("c1", fromClient.CorrelationId);

        await server.SendAsync(new IpcEnvelope(IpcProtocol.Version, "pong", "c1", Payload: "{}"));
        var fromServer = await client.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(fromServer);
        Assert.Equal("pong", fromServer!.Type);
    }
}
