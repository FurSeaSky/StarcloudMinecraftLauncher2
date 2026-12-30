using System.Net.Sockets;
using Starcloud.Ipc.exception;

namespace Starcloud.Ipc;

public static class IpcSocketClient
{
    public static async Task<IpcSocketConnection> ConnectAsync(
        string endpointPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(endpointPath))
        {
            throw new ArgumentException("IPC 端点路径不能为空。", nameof(endpointPath));
        }

        var fullPath = Path.GetFullPath(endpointPath);
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(fullPath), cancellationToken).ConfigureAwait(false);
            return new IpcSocketConnection(socket);
        }
        catch (OperationCanceledException)
        {
            socket.Dispose();
            throw;
        }
        catch (SocketException ex)
        {
            socket.Dispose();
            throw new IpcTransportException($"连接 IPC 端点 {fullPath} 失败：{ex.Message}", ex);
        }
        catch (Exception ex)
        {
            socket.Dispose();
            throw new IpcTransportException($"连接 IPC 端点 {fullPath} 失败：{ex.Message}", ex);
        }
    }
}
