using System.Collections.Concurrent;
using Starcloud.Ipc;
using Starcloud.Ipc.exception;
using Starcloud.Zygote.Communication;
using Starcloud.Zygote.Logging;
using Starcloud.Zygote.Logging.Intf;

namespace Starcloud.Zygote.Ipc;

public sealed class PluginIpcServer : IAsyncDisposable
{
    private readonly CommunicationHub _hub;
    private readonly IZygoteLogger _logger;
    private readonly IpcSocketServer _server;
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentDictionary<int, Task> _connections = new();
    private Task? _acceptLoop;
    private int _connectionId;
    private int _disposed;

    public PluginIpcServer(string endpointPath, CommunicationHub hub, IZygoteLogger logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(endpointPath);
        _hub = hub ?? throw new ArgumentNullException(nameof(hub));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        EndpointPath = Path.GetFullPath(endpointPath);
        _server = new IpcSocketServer(EndpointPath);
        _logger.Debug($"插件 IPC 端点已监听：{EndpointPath}");
    }

    public string EndpointPath { get; }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        _acceptLoop ??= Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        _logger.Debug("插件 IPC 接受循环已启动。");
        while (!cancellationToken.IsCancellationRequested)
        {
            IpcSocketConnection connection;
            try
            {
                connection = await _server.AcceptAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (IpcConnectionClosedException)
            {
                break;
            }
            catch (IpcException ex)
            {
                _logger.Warn($"接受插件 IPC 连接失败：{ex.Message}");
                continue;
            }

            var id = Interlocked.Increment(ref _connectionId);
            _logger.Debug($"已接受插件 IPC 连接 #{id}。");
            var task = HandleConnectionAsync(id, connection, cancellationToken);
            _connections[id] = task;
            _ = task.ContinueWith(
                _ => _connections.TryRemove(id, out var _),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        _logger.Debug("插件 IPC 接受循环已停止。");
    }

    private async Task HandleConnectionAsync(
        int connectionId,
        IpcSocketConnection connection,
        CancellationToken cancellationToken)
    {
        _logger.Trace($"开始处理插件 IPC 连接 #{connectionId}。");
        try
        {
            await _hub.HandlePluginConnectionAsync(connection, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _logger.Debug($"插件 IPC 连接 #{connectionId} 已取消。");
        }
        catch (Exception ex)
        {
            _logger.Error($"处理插件 IPC 连接 #{connectionId} 失败。", ex);
        }
        finally
        {
            _logger.Trace($"插件 IPC 连接 #{connectionId} 处理结束。");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _logger.Debug("正在关闭插件 IPC 服务端。");
        _cts.Cancel();
        if (_acceptLoop is not null)
        {
            try
            {
                await _acceptLoop.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                _logger.Warn("等待插件 IPC 接受循环退出超时。");
            }
            catch (OperationCanceledException)
            {
            }
        }

        await _server.DisposeAsync().ConfigureAwait(false);
        var pending = _connections.Values.ToArray();
        if (pending.Length > 0)
        {
            try
            {
                await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                _logger.Warn("等待插件 IPC 连接退出超时，剩余连接将被强制关闭。");
            }
            catch (Exception ex)
            {
                _logger.Warn($"等待插件 IPC 连接退出失败：{ex.Message}");
            }
        }

        _cts.Dispose();
        _logger.Debug("插件 IPC 服务端已关闭。");
    }
}
