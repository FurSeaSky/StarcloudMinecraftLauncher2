using System.Net.Sockets;
using Starcloud.Ipc.exception;

namespace Starcloud.Ipc;

public sealed class IpcSocketServer : IAsyncDisposable
{
    private readonly Socket _socket;
    private readonly string _endpointPath;
    private int _disposed;

    public IpcSocketServer(string endpointPath)
    {
        if (string.IsNullOrWhiteSpace(endpointPath))
        {
            throw new ArgumentException("IPC 端点路径不能为空。", nameof(endpointPath));
        }

        _endpointPath = Path.GetFullPath(endpointPath);
        if (!IpcSocketPath.FitsPlatformLimit(_endpointPath))
        {
            throw new IpcTransportException(
                $"IPC 端点路径过长（{_endpointPath.Length} 字符，最多 {IpcSocketPath.MaxPathLength}）：{_endpointPath}");
        }
        var directory = Path.GetDirectoryName(_endpointPath);
        var createdDirectory = false;
        if (!string.IsNullOrWhiteSpace(directory))
        {
            var directoryExisted = Directory.Exists(directory);
            Directory.CreateDirectory(directory);
            createdDirectory = !directoryExisted;
        }

        if (File.Exists(_endpointPath))
        {
            File.Delete(_endpointPath);
        }

        _socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            _socket.Bind(new UnixDomainSocketEndPoint(_endpointPath));
            _socket.Listen(1);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(_endpointPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                if (createdDirectory && !string.IsNullOrWhiteSpace(directory))
                {
                    File.SetUnixFileMode(
                        directory,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                }
            }
        }
        catch (SocketException ex)
        {
            _socket.Dispose();
            throw new IpcTransportException($"无法监听 IPC 端点 {_endpointPath}：{ex.Message}", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            _socket.Dispose();
            throw new IpcTransportException($"无法设置 IPC 端点权限：{ex.Message}", ex);
        }
    }

    public string EndpointPath => _endpointPath;

    public async Task<IpcSocketConnection> AcceptAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        try
        {
            var socket = await _socket.AcceptAsync(cancellationToken).ConfigureAwait(false);
            return new IpcSocketConnection(socket);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SocketException ex)
        {
            throw new IpcTransportException($"接受 IPC 连接失败：{ex.Message}", ex);
        }
        catch (ObjectDisposedException ex)
        {
            throw new IpcConnectionClosedException("IPC 服务端已关闭。", ex);
        }
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        _socket.Dispose();
        TryDeleteEndpoint();
        return ValueTask.CompletedTask;
    }

    private void TryDeleteEndpoint()
    {
        try
        {
            if (File.Exists(_endpointPath))
            {
                File.Delete(_endpointPath);
            }
        }
        catch (IOException)
        {
            // 清理阶段失败不影响进程退出；端点位于临时目录。
        }
        catch (UnauthorizedAccessException)
        {
            // 同上。
        }
    }
}
