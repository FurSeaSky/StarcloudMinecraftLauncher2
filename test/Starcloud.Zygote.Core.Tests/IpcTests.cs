using System.Net.Sockets;
using Starcloud.Ipc;
using Starcloud.Ipc.consts;
using Starcloud.Ipc.enums;
using Starcloud.Ipc.exception;
using Starcloud.Zygote.Contracts;
using Starcloud.Zygote.Contracts.consts;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class IpcTests
{
    [Fact]
    public async Task Socket_RoundTripsEnvelopeAndReportsCleanClose()
    {
        var path = IpcSocketPath.CreateTemporary("starcloud-test");
        await using var server = new IpcSocketServer(path);
        var acceptTask = server.AcceptAsync();
        await using var client = await IpcSocketClient.ConnectAsync(path);
        await using var serverConnection = await acceptTask;

        await client.SendAsync(new IpcEnvelope(IpcProtocol.Version, "test.ping", "c1", Payload: "{}"));
        var received = await serverConnection.ReceiveAsync();
        Assert.NotNull(received);
        Assert.Equal("test.ping", received!.Type);
        Assert.Equal("c1", received.CorrelationId);

        await client.DisposeAsync();
        Assert.Null(await serverConnection.ReceiveAsync());
    }

    [Fact]
    public async Task Codec_RejectsProtocolMismatchAndUnknownMessages()
    {
        await Task.CompletedTask;
        var mismatch = new IpcEnvelope(IpcProtocol.Version + 1, "test.ping");
        var ex = Assert.Throws<IpcProtocolException>(() => IpcMessageCodec.Encode(mismatch));
        Assert.Equal(IpcErrorCode.ProtocolMismatch, ex.ErrorCode);

        var invalid = Assert.Throws<IpcProtocolException>(() => IpcMessageCodec.Decode("not json"u8));
        Assert.Equal(IpcErrorCode.InvalidMessage, invalid.ErrorCode);

        var missingType = Assert.Throws<IpcProtocolException>(() =>
            IpcMessageCodec.Encode(new IpcEnvelope(IpcProtocol.Version, "")));
        Assert.Equal(IpcErrorCode.InvalidMessage, missingType.ErrorCode);
    }

    [Fact]
    public async Task ControlProtocol_RoundTripsHelloAndShutdown()
    {
        await Task.CompletedTask;
        var helloRequest = ZygoteControlProtocol.CreateHelloRequest(1234, "corr-1");
        var hello = ZygoteControlProtocol.ReadHelloRequest(helloRequest);
        Assert.Equal(1234, hello.ProcessId);
        Assert.Equal(ZygoteProcessProtocol.Version, hello.ProtocolVersion);

        var response = ZygoteControlProtocol.CreateHelloResponse(5678, "/data", "corr-1");
        var parsed = ZygoteControlProtocol.ReadHelloResponse(response, "corr-1");
        Assert.Equal(5678, parsed.ProcessId);
        Assert.Equal("/data", parsed.DataRoot);

        var badCorrelation = ZygoteControlProtocol.CreateHelloResponse(5678, "/data", "other");
        Assert.Throws<IpcProtocolException>(() => ZygoteControlProtocol.ReadHelloResponse(badCorrelation, "corr-1"));

        var shutdown = ZygoteControlProtocol.CreateShutdownResponse(true, null, "corr-2");
        Assert.True(ZygoteControlProtocol.ReadShutdownResponse(shutdown, "corr-2").Accepted);

        var refused = ZygoteControlProtocol.CreateShutdownResponse(false, "busy", "corr-2");
        var refusedEx = Assert.Throws<IpcProtocolException>(() =>
            ZygoteControlProtocol.ReadShutdownResponse(refused, "corr-2"));
        Assert.Equal(IpcErrorCode.HandlerFailed, refusedEx.ErrorCode);
    }

    [Fact]
    public async Task Socket_ReportsMalformedFrameAsProtocolError()
    {
        var path = IpcSocketPath.CreateTemporary("starcloud-test");
        await using var server = new IpcSocketServer(path);
        var acceptTask = server.AcceptAsync();
        using var raw = await ConnectRawAsync(path);
        await using var connection = await acceptTask;

        await raw.SendAsync(new byte[] { 0, 0, 0, 0 }, SocketFlags.None);
        var protocolEx = await Assert.ThrowsAsync<IpcProtocolException>(() => connection.ReceiveAsync());
        Assert.Equal(IpcErrorCode.InvalidMessage, protocolEx.ErrorCode);
    }

    [Fact]
    public async Task Socket_ReportsMidFrameCloseAsConnectionClosed()
    {
        var path = IpcSocketPath.CreateTemporary("starcloud-test");
        await using var server = new IpcSocketServer(path);
        var acceptTask = server.AcceptAsync();
        var raw = await ConnectRawAsync(path);
        await using var connection = await acceptTask;

        await raw.SendAsync(new byte[] { 0, 0, 0, 4 }, SocketFlags.None);
        raw.Dispose();
        var closedEx = await Assert.ThrowsAsync<IpcConnectionClosedException>(() => connection.ReceiveAsync());
        Assert.Contains("中途", closedEx.Message);
    }

    private static async Task<Socket> ConnectRawAsync(string path)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(path));
        return socket;
    }
}
