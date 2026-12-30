using Starcloud.Ipc;
using Starcloud.Plugin.Abstractions.Ipc;
using Starcloud.Plugin.Abstractions.Ipc.dto;
using Starcloud.Plugin.TestPlugin;
using Starcloud.Zygote.Bootstrap;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.Ipc;
using Starcloud.Zygote.enums;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

/// <summary>
/// Exercises the actual Unix-domain-socket server, authentication handshake,
/// remote request routing, and shutdown path with a published-style plugin directory.
/// </summary>
public sealed class PluginIpcEndToEndTests
{
    [Fact]
    public async Task SocketClient_AuthenticatesCallsDeployedPluginAndClosesOnServerShutdown()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginRoot = Path.Combine(root, "plugins");
        var pluginDirectory = Path.Combine(pluginRoot, "starcloud.test-plugin");
        Directory.CreateDirectory(pluginDirectory);

        try
        {
            CopyRequiredPluginFiles(pluginDirectory);

            var logger = new ZygoteTestLogger();
            await using var host = new ZygoteHost(
                logger,
                new ZygoteOptions(new[] { pluginRoot }, Path.Combine(root, "data")));
            host.Initialize();
            Assert.Empty(host.InvalidPlugins);
            await host.StartAsync();

            var pluginStatus = Assert.Single(host.Statuses);
            Assert.Equal(PluginState.Started, pluginStatus.State);

            var endpoint = Path.Combine(root, "plugin-ipc.sock");
            var server = new PluginIpcServer(endpoint, host.Hub, logger);
            server.Start();

            try
            {
                await using (var rejectedClient = await IpcSocketClient.ConnectAsync(endpoint))
                {
                    await rejectedClient.SendAsync(PluginIpcProtocol.CreateHelloRequest(
                        "external-test-client",
                        "bad-auth",
                        operations: Array.Empty<PluginOperationDescriptor>(),
                        authToken: "incorrect-token"));

                    var rejectedEnvelope = await rejectedClient.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
                    Assert.NotNull(rejectedEnvelope);
                    var rejected = PluginIpcProtocol.ReadHelloResponse(rejectedEnvelope!, "bad-auth");
                    Assert.False(rejected.Accepted);
                    Assert.Contains("认证失败", rejected.Error);
                }

                await using var client = await IpcSocketClient.ConnectAsync(endpoint);
                await client.SendAsync(PluginIpcProtocol.CreateHelloRequest(
                    "external-test-client",
                    "good-auth",
                    operations: Array.Empty<PluginOperationDescriptor>(),
                    authToken: host.Hub.AuthToken));

                var acceptedEnvelope = await client.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
                Assert.NotNull(acceptedEnvelope);
                var accepted = PluginIpcProtocol.ReadHelloResponse(acceptedEnvelope!, "good-auth");
                Assert.True(accepted.Accepted, accepted.Error);

                await client.SendAsync(PluginIpcProtocol.CreateServiceCallRequest(
                    "starcloud.test-plugin",
                    "echo",
                    "socket-e2e-ok",
                    "echo-call-1",
                    "external-test-client",
                    "starcloud.test-plugin"));

                var responseEnvelope = await client.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
                Assert.NotNull(responseEnvelope);
                var response = PluginIpcProtocol.ReadServiceCallResponse(responseEnvelope!, "echo-call-1");
                Assert.True(response.Success, response.Error);
                Assert.Equal("socket-e2e-ok", response.Result);

                await host.StopAllAsync();
                Assert.Contains(logger.Entries, entry => entry.Message.Contains("TestPlugin 停止"));
            }
            finally
            {
                await server.DisposeAsync();
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void CopyRequiredPluginFiles(string pluginDirectory)
    {
        var testPluginAssembly = Path.Combine(AppContext.BaseDirectory, "Starcloud.Plugin.TestPlugin.dll");
        var basePluginAssembly = Path.Combine(AppContext.BaseDirectory, "Starcloud.Plugin.BasePlugin.dll");
        var manifest = Path.Combine(AppContext.BaseDirectory, "TestPlugin.plugin.json");

        Assert.True(File.Exists(testPluginAssembly), $"TestPlugin assembly missing: {testPluginAssembly}");
        Assert.True(File.Exists(basePluginAssembly), $"BasePlugin assembly missing: {basePluginAssembly}");
        Assert.True(File.Exists(manifest), $"TestPlugin manifest missing: {manifest}");

        File.Copy(testPluginAssembly, Path.Combine(pluginDirectory, Path.GetFileName(testPluginAssembly)));
        File.Copy(basePluginAssembly, Path.Combine(pluginDirectory, Path.GetFileName(basePluginAssembly)));
        File.Copy(manifest, Path.Combine(pluginDirectory, "plugin.json"));
    }
}
