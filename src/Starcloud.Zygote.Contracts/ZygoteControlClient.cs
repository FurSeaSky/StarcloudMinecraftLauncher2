using Starcloud.Ipc;
using Starcloud.Ipc.exception;
using Starcloud.Zygote.Contracts.dto;

namespace Starcloud.Zygote.Contracts;

public sealed class ZygoteControlClient
{
    private readonly IpcSocketConnection _connection;

    public ZygoteControlClient(IpcSocketConnection connection)
    {
        _connection = connection;
    }

    public async Task<ZygoteHelloPayload> HandshakeAsync(int kernelPid, CancellationToken cancellationToken = default)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        await _connection.SendAsync(
            ZygoteControlProtocol.CreateHelloRequest(kernelPid, correlationId),
            cancellationToken).ConfigureAwait(false);

        var response = await _connection.ReceiveAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new IpcConnectionClosedException("Zygote 在握手响应前关闭了 IPC 连接。");
        return ZygoteControlProtocol.ReadHelloResponse(response, correlationId);
    }

    public async Task RequestShutdownAsync(CancellationToken cancellationToken = default)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        await _connection.SendAsync(
            ZygoteControlProtocol.CreateShutdownRequest(correlationId),
            cancellationToken).ConfigureAwait(false);

        var response = await _connection.ReceiveAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new IpcConnectionClosedException("Zygote 在关闭响应前关闭了 IPC 连接。");
        ZygoteControlProtocol.ReadShutdownResponse(response, correlationId);
    }
}
