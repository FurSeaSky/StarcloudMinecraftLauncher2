namespace Starcloud.Ipc;

public interface IIpcConnection : IAsyncDisposable
{
    ValueTask SendAsync(IpcEnvelope envelope, CancellationToken cancellationToken = default);

    Task<IpcEnvelope?> ReceiveAsync(CancellationToken cancellationToken = default);
}
