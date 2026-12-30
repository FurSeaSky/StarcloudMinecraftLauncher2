using Starcloud.Ipc;
using Starcloud.Plugin.Abstractions.Ipc;
using Starcloud.Plugin.Abstractions.Ipc.dto;
using Starcloud.Zygote.Communication;
using Starcloud.Zygote.Ipc;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

/// <summary>
/// Exercises the real Unix-domain-socket server, authentication handshake,
/// remote operation registration, request/response routing, and shutdown.
/// </summary>
public sealed class PluginIpcEndToEndTests
{
    [Fact]
    public async Task SocketClient_AuthenticatesRoutesRequestAndClosesCleanly()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var logger = new ZygoteTestLogger();
        await using var hub = new CommunicationHub(logger, authToken: "integration-test-token");
        var endpoint = IpcSocketPath.CreateTemporary("plugin-ipc");
        await using var server = new PluginIpcServer(endpoint, hub, logger);
        server.Start();

        try
        {
            await using (var rejectedClient = await IpcSocketClient.ConnectAsync(endpoint)
                .WaitAsync(TimeSpan.FromSeconds(5)))
            {
                await rejectedClient.SendAsync(PluginIpcProtocol.CreateHelloRequest(
                    "starcloud.test-plugin",
                    "bad-auth",
                    operations: new[] { new PluginOperationDescriptor("starcloud.test-plugin", "echo") },
                    authToken: "incorrect-token"));

                var rejectedEnvelope = await rejectedClient.ReceiveAsync()
                    .WaitAsync(TimeSpan.FromSeconds(5));
                Assert.NotNull(rejectedEnvelope);
                var rejected = PluginIpcProtocol.ReadHelloResponse(rejectedEnvelope!, "bad-auth");
                Assert.False(rejected.Accepted);
                Assert.Contains("认证失败", rejected.Error);
            }

            await using (var client = await IpcSocketClient.ConnectAsync(endpoint)
                .WaitAsync(TimeSpan.FromSeconds(5)))
            {
                await client.SendAsync(PluginIpcProtocol.CreateHelloRequest(
                    "starcloud.test-plugin",
                    "good-auth",
                    operations: new[] { new PluginOperationDescriptor("starcloud.test-plugin", "echo") },
                    authToken: hub.AuthToken));

                var acceptedEnvelope = await client.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
                Assert.NotNull(acceptedEnvelope);
                var accepted = PluginIpcProtocol.ReadHelloResponse(acceptedEnvelope!, "good-auth");
                Assert.True(accepted.Accepted, accepted.Error);

                using var callCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var callTask = hub.CallAsync(
                    "integration-test-caller",
                    "starcloud.test-plugin",
                    "echo",
                    "socket-e2e-ok",
                    callCts.Token);

                var requestEnvelope = await client.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
                Assert.NotNull(requestEnvelope);
                Assert.Equal(PluginIpcProtocol.ServiceCallRequestType, requestEnvelope!.Type);
                var request = PluginIpcProtocol.ReadServiceCallRequest(requestEnvelope);
                Assert.Equal("starcloud.test-plugin", request.Contract);
                Assert.Equal("echo", request.Operation);
                Assert.Equal("socket-e2e-ok", request.Payload);

                await client.SendAsync(PluginIpcProtocol.CreateServiceCallResponse(
                    new PluginServiceCallResult(true, "socket-e2e-ok"),
                    requestEnvelope.CorrelationId));

                var result = await callTask.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.True(result.Success, result.Error);
                Assert.Equal("socket-e2e-ok", result.Result);
            }

            await server.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Contains(logger.Entries, entry =>
                entry.Message.Contains("插件 IPC 接受循环已停止"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
