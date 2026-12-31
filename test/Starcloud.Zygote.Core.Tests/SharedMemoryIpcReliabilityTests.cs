using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.Versioning;
using Starcloud.Ipc;
using Starcloud.Ipc.consts;
using Starcloud.Ipc.enums;
using Starcloud.Ipc.exception;
using Starcloud.Plugin.Abstractions.Ipc;
using Starcloud.Plugin.Abstractions.Ipc.dto;
using Starcloud.Zygote.Communication;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class SharedMemoryIpcReliabilityTests
{
    private const string Token = "test-token";
    private const int Magic = 0x53434D31;
    private const int LayoutVersion = 1;
    private const long HeaderSize = 192;
    private const long ServerWriteOffset = 64;
    private const long ServerReadOffset = 72;
    private const long ClientWriteOffset = 128;
    private const long ClientReadOffset = 136;
    private const string HelperExecutableName = "Starcloud.KernelCore.Tests.Helper";

    [UnixFact]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    public async Task CreateServer_RestrictsDirectoryAndFilePermissions()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var ipcDir = Path.Combine(root, "ipc");
        var path = Path.Combine(ipcDir, "channel.smem");
        await using var server = SharedMemoryIpcConnection.CreateServer(path);

        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
            File.GetUnixFileMode(ipcDir));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite,
            File.GetUnixFileMode(path));
    }

    [UnixFact]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    public async Task SocketServer_RestrictsEndpointAndDirectoryPermissions()
    {
        var root = CreateShortTempDir();
        var ipcDir = Path.Combine(root, "ipc");
        var endpoint = Path.Combine(ipcDir, "plugin.sock");
        Assert.True(IpcSocketPath.FitsPlatformLimit(endpoint));
        await using var server = new IpcSocketServer(endpoint);

        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
            File.GetUnixFileMode(ipcDir));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite,
            File.GetUnixFileMode(endpoint));
    }

    [UnixFact]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    public async Task CreateServer_RestrictsPermissionsOfExistingDirectory()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var ipcDir = Path.Combine(root, "ipc");
        Directory.CreateDirectory(ipcDir);
        File.SetUnixFileMode(ipcDir, UnixFileMode.UserRead | UnixFileMode.UserWrite |
            UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupWrite |
            UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite |
            UnixFileMode.OtherExecute);

        await using var server = SharedMemoryIpcConnection.CreateServer(Path.Combine(ipcDir, "channel.smem"));

        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
            File.GetUnixFileMode(ipcDir));
    }

    [UnixFact]
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    public void IpcServers_RejectSymlinkedPrivateDirectory()
    {
        var root = CreateShortTempDir();
        var realDirectory = Path.Combine(root, "real-ipc");
        Directory.CreateDirectory(realDirectory);
        var ipcDirectory = Path.Combine(root, "ipc");
        Directory.CreateSymbolicLink(ipcDirectory, realDirectory);

        Assert.Throws<UnauthorizedAccessException>(() =>
            SharedMemoryIpcConnection.CreateServer(Path.Combine(ipcDirectory, "channel.smem")));
        Assert.Throws<UnauthorizedAccessException>(() =>
            new IpcSocketServer(Path.Combine(ipcDirectory, "plugin.sock")));
    }

    [Fact]
    public async Task ConnectAsync_TimesOutWhenHeaderIsNotInitialized()
    {
        var path = CreateChannelPath();
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            stream.SetLength(HeaderSize + 2L * SharedMemoryIpcConnection.MinCapacity);
        }

        var exception = await Assert.ThrowsAsync<IpcTransportException>(
            () => SharedMemoryIpcConnection.ConnectAsync(path, timeout: TimeSpan.FromMilliseconds(200)));
        Assert.Contains("共享内存通道头尚未初始化", exception.Message);
    }

    [Fact]
    public async Task ConnectAsync_TimesOutWhenFileLengthDoesNotMatchHeaderCapacity()
    {
        var path = CreateChannelPath();
        var fileLength = HeaderSize + 2L * SharedMemoryIpcConnection.MinCapacity;
        WriteRawHeader(path, Magic, LayoutVersion, capacity: 32 * 1024, fileLength);

        var exception = await Assert.ThrowsAsync<IpcTransportException>(
            () => SharedMemoryIpcConnection.ConnectAsync(path, timeout: TimeSpan.FromMilliseconds(200)));
        Assert.Contains("共享内存通道文件长度与头声明不一致", exception.Message);
    }

    [Fact]
    public async Task ConnectAsync_RejectsCapacityMismatch()
    {
        var path = CreateChannelPath();
        await using var server = SharedMemoryIpcConnection.CreateServer(path, capacity: 32 * 1024);

        var exception = await Assert.ThrowsAsync<IpcProtocolException>(
            () => SharedMemoryIpcConnection.ConnectAsync(path, expectedCapacity: 64 * 1024));
        Assert.Equal(IpcErrorCode.InvalidMessage, exception.ErrorCode);
        Assert.Contains("容量不匹配", exception.Message);
        Assert.Contains("期望 65536", exception.Message);
        Assert.Contains("实际 32768", exception.Message);
    }

    [Fact]
    public async Task ConnectAsync_RejectsHeaderWithInvalidCapacity()
    {
        var path = CreateChannelPath();
        var fileLength = HeaderSize + 2L * SharedMemoryIpcConnection.MinCapacity;
        WriteRawHeader(path, Magic, LayoutVersion, capacity: 1024, fileLength);

        var exception = await Assert.ThrowsAsync<IpcProtocolException>(
            () => SharedMemoryIpcConnection.ConnectAsync(path, timeout: TimeSpan.FromMilliseconds(200)));
        Assert.Equal(IpcErrorCode.InvalidMessage, exception.ErrorCode);
        Assert.Contains("容量非法", exception.Message);
    }

    [Fact]
    public async Task ReceiveAsync_RejectsCorruptedSequences()
    {
        var path = CreateChannelPath();
        await using var server = SharedMemoryIpcConnection.CreateServer(path);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path);

        WriteInt64(path, ServerWriteOffset, 5);
        WriteInt64(path, ServerReadOffset, 10);
        var readBeforeWrite = await Assert.ThrowsAsync<IpcProtocolException>(
            () => client.ReceiveAsync(CancellationToken.None));
        Assert.Equal(IpcErrorCode.InvalidMessage, readBeforeWrite.ErrorCode);
        Assert.Contains("读写序号状态损坏", readBeforeWrite.Message);

        WriteInt64(path, ServerWriteOffset, -1);
        WriteInt64(path, ServerReadOffset, 0);
        var negative = await Assert.ThrowsAsync<IpcProtocolException>(
            () => client.ReceiveAsync(CancellationToken.None));
        Assert.Contains("读写序号状态损坏", negative.Message);

        WriteInt64(path, ServerWriteOffset, server.Capacity + 1);
        WriteInt64(path, ServerReadOffset, 0);
        var overflow = await Assert.ThrowsAsync<IpcProtocolException>(
            () => client.ReceiveAsync(CancellationToken.None));
        Assert.Contains("读写序号状态损坏", overflow.Message);
    }

    [Fact]
    public async Task SendAsync_RejectsCorruptedSequences()
    {
        var path = CreateChannelPath();
        await using var server = SharedMemoryIpcConnection.CreateServer(path);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path);

        WriteInt64(path, ClientWriteOffset, 0);
        WriteInt64(path, ClientReadOffset, 10);
        var exception = await Assert.ThrowsAsync<IpcProtocolException>(
            async () => await client.SendAsync(new IpcEnvelope(IpcProtocol.Version, "ping", "c1", Payload: "{}")));
        Assert.Equal(IpcErrorCode.InvalidMessage, exception.ErrorCode);
        Assert.Contains("读写序号状态损坏", exception.Message);
    }

    [Fact]
    public async Task ReceiveAsync_RejectsCorruptedFrames()
    {
        var path = CreateChannelPath();
        await using var server = SharedMemoryIpcConnection.CreateServer(path);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path);

        WriteFrameLength(path, length: 0, writeSequence: 4);
        var zeroLength = await Assert.ThrowsAsync<IpcProtocolException>(
            () => client.ReceiveAsync(CancellationToken.None));
        Assert.Equal(IpcErrorCode.InvalidMessage, zeroLength.ErrorCode);
        Assert.Contains("IPC 帧长度无效：0", zeroLength.Message);

        WriteFrameLength(path, length: -5, writeSequence: 4);
        var negativeLength = await Assert.ThrowsAsync<IpcProtocolException>(
            () => client.ReceiveAsync(CancellationToken.None));
        Assert.Contains("IPC 帧长度无效：-5", negativeLength.Message);

        WriteFrameLength(path, length: IpcProtocol.MaxMessageBytes + 1, writeSequence: 4);
        var tooLarge = await Assert.ThrowsAsync<IpcProtocolException>(
            () => client.ReceiveAsync(CancellationToken.None));
        Assert.Equal(IpcErrorCode.MessageTooLarge, tooLarge.ErrorCode);
        Assert.Contains("超过上限", tooLarge.Message);

        WriteFrameLength(path, length: 10, writeSequence: 9);
        var incomplete = await Assert.ThrowsAsync<IpcProtocolException>(
            () => client.ReceiveAsync(CancellationToken.None));
        Assert.Equal(IpcErrorCode.InvalidMessage, incomplete.ErrorCode);
        Assert.Contains("共享内存帧数据不完整", incomplete.Message);

        WriteBigEndianInt32(path, HeaderSize, 4);
        WriteBytes(path, HeaderSize + 4, "xxxx"u8.ToArray());
        WriteInt64(path, ServerWriteOffset, 8);
        WriteInt64(path, ServerReadOffset, 0);
        var invalidJson = await Assert.ThrowsAsync<IpcProtocolException>(
            () => client.ReceiveAsync(CancellationToken.None));
        Assert.Contains("IPC 消息 JSON 无效", invalidJson.Message);
    }

    [Fact]
    public async Task SendAsync_RejectsFrameLargerThanCapacityAndStaysUsable()
    {
        var path = CreateChannelPath();
        var capacity = SharedMemoryIpcConnection.MinCapacity;
        await using var server = SharedMemoryIpcConnection.CreateServer(path, capacity);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path, expectedCapacity: capacity);

        var oversized = new IpcEnvelope(
            IpcProtocol.Version,
            "big",
            "c1",
            Payload: new string('a', capacity));
        var exception = await Assert.ThrowsAsync<IpcProtocolException>(
            async () => await client.SendAsync(oversized));
        Assert.Equal(IpcErrorCode.MessageTooLarge, exception.ErrorCode);
        Assert.Contains("超过通道容量", exception.Message);

        await client.SendAsync(new IpcEnvelope(IpcProtocol.Version, "small", "c2", Payload: "{}"));
        var received = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(received);
        Assert.Equal("small", received!.Type);
        Assert.Equal("c2", received.CorrelationId);
    }

    [Fact]
    public async Task SendAsync_BlocksUntilPeerDrainsRingBuffer()
    {
        var path = CreateChannelPath();
        var capacity = SharedMemoryIpcConnection.MinCapacity;
        await using var server = SharedMemoryIpcConnection.CreateServer(path, capacity);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path, expectedCapacity: capacity);

        var bigPayload = new string('a', 12_000);
        await client.SendAsync(new IpcEnvelope(IpcProtocol.Version, "big", "c1", Payload: bigPayload));

        var blocked = client.SendAsync(
            new IpcEnvelope(IpcProtocol.Version, "big", "c2", Payload: bigPayload)).AsTask();
        await Task.Delay(150);
        Assert.False(blocked.IsCompleted);

        var first = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(first);
        Assert.Equal("c1", first!.CorrelationId);

        await blocked.WaitAsync(TimeSpan.FromSeconds(5));
        var second = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(second);
        Assert.Equal("c2", second!.CorrelationId);
        Assert.Equal(bigPayload, second.Payload);
    }

    [Fact]
    public async Task SendAsync_CancelWhileWaitingForSpaceKeepsRingBufferConsistent()
    {
        var path = CreateChannelPath();
        var capacity = SharedMemoryIpcConnection.MinCapacity;
        await using var server = SharedMemoryIpcConnection.CreateServer(path, capacity);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path, expectedCapacity: capacity);

        var correlationIds = new List<string>();
        using var fillCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        while (true)
        {
            var correlationId = "fill-" + correlationIds.Count;
            try
            {
                await client.SendAsync(
                    new IpcEnvelope(IpcProtocol.Version, "fill", correlationId, Payload: "{}"),
                    fillCts.Token);
                correlationIds.Add(correlationId);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        Assert.NotEmpty(correlationIds);
        for (var i = 0; i < correlationIds.Count; i++)
        {
            var received = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.NotNull(received);
            Assert.Equal(correlationIds[i], received!.CorrelationId);
        }

        using var probeCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => server.ReceiveAsync(probeCts.Token));

        await client.SendAsync(new IpcEnvelope(IpcProtocol.Version, "after", "after-cancel", Payload: "{}"));
        var after = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(after);
        Assert.Equal("after-cancel", after!.CorrelationId);
    }

    [Fact]
    public async Task ReceiveAsync_HonorsCancellationWithoutCorruptingState()
    {
        var path = CreateChannelPath();
        await using var server = SharedMemoryIpcConnection.CreateServer(path);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path);

        using var cancelCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ReceiveAsync(cancelCts.Token));

        await client.SendAsync(new IpcEnvelope(IpcProtocol.Version, "ping", "c1", Payload: "{}"));
        var received = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(received);
        Assert.Equal("ping", received!.Type);
        Assert.Equal("c1", received.CorrelationId);
    }

    [Fact]
    public async Task RingBuffer_WrapsAroundWithoutCorruptingFrames()
    {
        var path = CreateChannelPath();
        var capacity = SharedMemoryIpcConnection.MinCapacity;
        await using var server = SharedMemoryIpcConnection.CreateServer(path, capacity);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path, expectedCapacity: capacity);

        var payload = new string('b', 512);
        for (var i = 0; i < 200; i++)
        {
            var correlationId = "wrap-" + i;
            await client.SendAsync(new IpcEnvelope(IpcProtocol.Version, "ping", correlationId, Payload: payload));
            var received = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.NotNull(received);
            Assert.Equal(correlationId, received!.CorrelationId);
            Assert.Equal(payload, received.Payload);
        }
    }

    [Fact]
    public async Task ServerDispose_DeletesBackingFileAndIsIdempotent()
    {
        var path = CreateChannelPath();
        var server = SharedMemoryIpcConnection.CreateServer(path);
        await using var client = await SharedMemoryIpcConnection.ConnectAsync(path);
        Assert.True(File.Exists(path));

        await server.DisposeAsync();
        await server.DisposeAsync();
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Hub_SharedMemorySessionReleasesResourcesWhenControlSocketCloses()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var logger = new ZygoteTestLogger();
        await using var hub = new CommunicationHub(logger, Token, root);

        var endpoint = IpcSocketPath.CreateTemporary("starcloud-smem-control");
        await using var server = new IpcSocketServer(endpoint);
        var acceptTask = server.AcceptAsync();
        var handlerTask = Task.Run(async () =>
        {
            var connection = await acceptTask;
            await hub.HandlePluginConnectionAsync(connection, CancellationToken.None);
        });

        var socketClient = await IpcSocketClient.ConnectAsync(endpoint);
        await socketClient.SendAsync(PluginIpcProtocol.CreateHelloRequest(
            "remote-plugin",
            "hello-control",
            operations: new[] { new PluginOperationDescriptor("calc", "slow") },
            authToken: Token,
            transport: PluginIpcProtocol.TransportSharedMemory));
        var ackEnvelope = await socketClient.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(ackEnvelope);
        var ack = PluginIpcProtocol.ReadHelloResponse(ackEnvelope!, "hello-control");
        Assert.True(ack.Accepted);
        var sharedMemoryPath = ack.SharedMemoryPath!;
        Assert.True(File.Exists(sharedMemoryPath));
        Assert.Contains("remote-plugin", hub.GetRemotePluginIds());

        var sharedMemoryClient = await SharedMemoryIpcConnection.ConnectAsync(sharedMemoryPath);
        try
        {
            var callTask = hub.CallAsync("tester", "calc", "slow", "1", CancellationToken.None);
            var request = await sharedMemoryClient.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.NotNull(request);
            Assert.Equal(PluginIpcProtocol.ServiceCallRequestType, request!.Type);

            await socketClient.DisposeAsync();
            await handlerTask.WaitAsync(TimeSpan.FromSeconds(5));
            var callResult = await callTask.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(callResult.Success);
            Assert.Equal("transport", callResult.ErrorCode);
            Assert.False(File.Exists(sharedMemoryPath));
            Assert.Empty(hub.GetRemotePluginIds());
        }
        finally
        {
            await sharedMemoryClient.DisposeAsync();
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task MultiProcessHelper_EchoesFramesAcrossSharedMemory()
    {
        var path = CreateChannelPath();
        await using var server = SharedMemoryIpcConnection.CreateServer(path, capacity: 64 * 1024);
        using var helper = StartHelper(path);

        for (var i = 0; i < 50; i++)
        {
            var correlationId = "mp-" + i;
            var payload = "{\"n\":" + i + "}";
            await server.SendAsync(new IpcEnvelope(IpcProtocol.Version, "ping", correlationId, Payload: payload));
            var echoed = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.NotNull(echoed);
            Assert.Equal(correlationId, echoed!.CorrelationId);
            Assert.Equal(payload, echoed.Payload);
        }

        await server.SendAsync(new IpcEnvelope(IpcProtocol.Version, "stop", "stop", Payload: "{}"));
        await AssertHelperExitedAsync(helper, 0);
    }

    [Fact]
    public async Task MultiProcessHelper_HandlesConcurrentSendWithoutLossOrDuplication()
    {
        var path = CreateChannelPath();
        await using var server = SharedMemoryIpcConnection.CreateServer(path, capacity: 64 * 1024);
        using var helper = StartHelper(path);

        const int workers = 4;
        const int perWorker = 25;
        var expected = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        var received = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        var senders = Enumerable.Range(0, workers).Select(worker => Task.Run(async () =>
        {
            for (var i = 0; i < perWorker; i++)
            {
                var correlationId = "w" + worker + "-" + i;
                var payload = "{\"worker\":" + worker + ",\"index\":" + i + "}";
                expected[correlationId] = payload;
                await server.SendAsync(new IpcEnvelope(IpcProtocol.Version, "ping", correlationId, Payload: payload));
            }
        })).ToArray();

        var receiver = Task.Run(async () =>
        {
            for (var i = 0; i < workers * perWorker; i++)
            {
                var envelope = await server.ReceiveAsync();
                Assert.NotNull(envelope);
                Assert.True(received.TryAdd(envelope!.CorrelationId!, envelope.Payload!));
            }
        });

        await Task.WhenAll(senders);
        await receiver.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Equal(expected.Count, received.Count);
        foreach (var pair in expected)
        {
            Assert.Equal(pair.Value, received[pair.Key]);
        }

        await server.SendAsync(new IpcEnvelope(IpcProtocol.Version, "stop", "stop", Payload: "{}"));
        await AssertHelperExitedAsync(helper, 0);
    }

    [Fact]
    public async Task PeerProcessKilled_ChannelCanBeDisposedWithoutCorruptingState()
    {
        var path = CreateChannelPath();
        var server = SharedMemoryIpcConnection.CreateServer(path, capacity: 64 * 1024);
        using var helper = StartHelper(path);
        await server.SendAsync(new IpcEnvelope(IpcProtocol.Version, "ping", "c1", Payload: "{}"));
        var echoed = await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(echoed);
        Assert.Equal("ping", echoed!.Type);

        helper.Kill(entireProcessTree: true);
        await helper.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));

        using var probeCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => server.ReceiveAsync(probeCts.Token));

        await server.DisposeAsync();
        Assert.False(File.Exists(path));
    }


    private static string CreateShortTempDir()
    {
        var endpoint = IpcSocketPath.CreateTemporary("sc");
        var temporaryRoot = Path.GetDirectoryName(endpoint) ?? Path.GetTempPath();
        var directory = Path.Combine(temporaryRoot, "sc-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static string CreateChannelPath(string name = "channel.smem") =>
        Path.Combine(ManifestAndDiscoveryTests.CreateTempDir(), name);

    private static string HelperExecutablePath()
    {
        var path = Path.Combine(AppContext.BaseDirectory, HelperExecutableName);
        return File.Exists(path) ? path : path + ".exe";
    }

    private static Process StartHelper(string path)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = HelperExecutablePath(),
            UseShellExecute = false,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("smem-echo");
        startInfo.ArgumentList.Add("--smem-path");
        startInfo.ArgumentList.Add(path);
        var process = Process.Start(startInfo);
        Assert.NotNull(process);
        return process!;
    }

    private static async Task AssertHelperExitedAsync(Process process, int expectedExitCode)
    {
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        var stderr = await process.StandardError.ReadToEndAsync();
        Assert.True(process.ExitCode == expectedExitCode, $"helper exit {process.ExitCode}, stderr: {stderr}");
    }

    private static void WriteRawHeader(string path, int magic, int version, int capacity, long fileLength)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.ReadWrite);
        stream.SetLength(fileLength);
        WriteNativeInt32(stream, 0, magic);
        WriteNativeInt32(stream, 4, version);
        WriteNativeInt32(stream, 8, capacity);
    }

    private static void WriteFrameLength(string path, int length, long writeSequence)
    {
        WriteBigEndianInt32(path, HeaderSize, length);
        WriteInt64(path, ServerWriteOffset, writeSequence);
        WriteInt64(path, ServerReadOffset, 0);
    }

    private static void WriteNativeInt32(FileStream stream, long offset, int value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        stream.Position = offset;
        stream.Write(buffer);
    }

    private static void WriteBigEndianInt32(string path, long offset, int value)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(buffer, value);
        stream.Position = offset;
        stream.Write(buffer);
    }

    private static void WriteInt64(string path, long offset, long value)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        Span<byte> buffer = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(buffer, value);
        stream.Position = offset;
        stream.Write(buffer);
    }

    private static void WriteBytes(string path, long offset, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        stream.Position = offset;
        stream.Write(bytes);
    }
}
