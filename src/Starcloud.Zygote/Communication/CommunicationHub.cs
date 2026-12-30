using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Starcloud.Ipc;
using Starcloud.Ipc.enums;
using Starcloud.Ipc.exception;
using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.Abstractions.Ipc;
using Starcloud.Plugin.Abstractions.Ipc.dto;
using Starcloud.Zygote.Logging.Intf;

namespace Starcloud.Zygote.Communication;

public sealed class CommunicationHub : IAsyncDisposable
{
    public static readonly TimeSpan DefaultCallTimeout = TimeSpan.FromSeconds(30);

    private readonly record struct OperationKey(string Contract, string Operation);

    private sealed record OperationRegistration(
        string OwnerPluginId,
        Func<string?, CancellationToken, Task<string?>> Handler,
        bool Idempotent);

    private sealed class RemoteSession
    {
        public RemoteSession(IIpcConnection connection)
        {
            Connection = connection;
            LifetimeCts = new CancellationTokenSource();
        }

        public IIpcConnection Connection { get; }

        public CancellationTokenSource LifetimeCts { get; }

        public ConcurrentDictionary<string, PendingCall> PendingCalls { get; } = new(StringComparer.Ordinal);
    }

    private sealed class PendingCall
    {
        public PendingCall(string contract, string operation, string? payload, bool retryOnReconnect)
        {
            Contract = contract;
            Operation = operation;
            Payload = payload;
            RetryOnReconnect = retryOnReconnect;
        }

        public string Contract { get; }

        public string Operation { get; }

        public string? Payload { get; }

        public bool RetryOnReconnect { get; }

        public TaskCompletionSource<PluginServiceCallResult> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class RemoteCallInterruptedException : Exception
    {
        public RemoteCallInterruptedException(string message)
            : base(message)
        {
        }
    }

    private sealed class RemoteRoute
    {
        private readonly object _gate = new();
        private Dictionary<OperationKey, bool> _operations = new();
        private RemoteSession? _session;
        private TaskCompletionSource _sessionChanged = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public RemoteRoute(string pluginId)
        {
            PluginId = pluginId;
        }

        public string PluginId { get; }

        public RemoteSession? CurrentSession
        {
            get
            {
                lock (_gate)
                {
                    return _session;
                }
            }
        }

        public bool HasOperation(OperationKey key)
        {
            lock (_gate)
            {
                return _operations.ContainsKey(key);
            }
        }

        public bool IsIdempotent(OperationKey key)
        {
            lock (_gate)
            {
                return _operations.TryGetValue(key, out var idempotent) && idempotent;
            }
        }

        public void UpdateOperations(IEnumerable<PluginOperationDescriptor> operations)
        {
            var snapshot = new Dictionary<OperationKey, bool>();
            foreach (var operation in operations)
            {
                snapshot[new OperationKey(operation.Contract, operation.Operation)] = operation.Idempotent;
            }

            lock (_gate)
            {
                _operations = snapshot;
            }
        }

        public RemoteSession? SwapSession(RemoteSession session)
        {
            RemoteSession? previous;
            TaskCompletionSource changed;
            lock (_gate)
            {
                previous = _session;
                _session = session;
                changed = _sessionChanged;
                _sessionChanged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            changed.TrySetResult();
            return previous;
        }

        public bool TryRemoveSession(RemoteSession session)
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_session, session))
                {
                    return false;
                }

                _session = null;
                return true;
            }
        }

        public async Task<RemoteSession?> WaitForSessionAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                RemoteSession? session;
                Task changed;
                lock (_gate)
                {
                    session = _session;
                    if (session is not null)
                    {
                        return session;
                    }

                    changed = _sessionChanged.Task;
                }

                await changed.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private sealed record TopicSubscription(string OwnerPluginId, Action<string?> Handler);

    private readonly ConcurrentDictionary<OperationKey, OperationRegistration> _operations = new();
    private readonly ConcurrentDictionary<string, RemoteRoute> _routes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, List<TopicSubscription>> _topicSubscribers = new(StringComparer.Ordinal);
    private readonly IZygoteLogger _logger;
    private readonly object _topicGate = new();
    private readonly string? _sharedMemoryDirectory;

    public CommunicationHub(IZygoteLogger logger, string? authToken = null, string? sharedMemoryDirectory = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _sharedMemoryDirectory = string.IsNullOrWhiteSpace(sharedMemoryDirectory)
            ? null
            : Path.GetFullPath(sharedMemoryDirectory);
        if (authToken is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(authToken);
            AuthToken = authToken;
        }
        else
        {
            AuthToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        }
    }

    public string AuthToken { get; }

    public void RegisterOperation(
        string ownerPluginId,
        string contract,
        string operation,
        Func<string?, CancellationToken, Task<string?>> handler) =>
        RegisterOperation(ownerPluginId, contract, operation, handler, idempotent: false);

    public void RegisterOperation(
        string ownerPluginId,
        string contract,
        string operation,
        Func<string?, CancellationToken, Task<string?>> handler,
        bool idempotent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerPluginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(contract);
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentNullException.ThrowIfNull(handler);

        _operations[new OperationKey(contract, operation)] =
            new OperationRegistration(ownerPluginId, handler, idempotent);
        _logger.Debug($"注册服务操作：{contract}.{operation}（插件 {ownerPluginId}，幂等={idempotent}）。");
    }

    public void UnregisterPluginOperations(string ownerPluginId)
    {
        var removed = 0;
        foreach (var pair in _operations)
        {
            if (string.Equals(pair.Value.OwnerPluginId, ownerPluginId, StringComparison.Ordinal) &&
                _operations.TryRemove(pair.Key, out _))
            {
                removed++;
            }
        }

        if (removed > 0)
        {
            _logger.Debug($"插件 {ownerPluginId} 已注销 {removed} 个服务操作。");
        }
    }

    public IPluginCommunication CreatePluginCommunication(string pluginId) => new PluginCommunication(this, pluginId);

    public IDisposable SubscribeTopic(string ownerPluginId, string topic, Action<string?> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerPluginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(handler);

        var subscription = new TopicSubscription(ownerPluginId, payload =>
        {
            try
            {
                handler(payload);
            }
            catch (Exception ex)
            {
                _logger.Error($"插件 {ownerPluginId} 处理事件主题 {topic} 失败。", ex);
            }
        });
        var list = _topicSubscribers.GetOrAdd(topic, static _ => new List<TopicSubscription>());
        lock (_topicGate)
        {
            list.Add(subscription);
        }

        _logger.Debug($"插件 {ownerPluginId} 订阅主题：{topic}。");
        return new TopicHandle(this, topic, subscription);
    }

    public int UnsubscribePluginTopics(string ownerPluginId)
    {
        var removed = 0;
        lock (_topicGate)
        {
            foreach (var pair in _topicSubscribers)
            {
                removed += pair.Value.RemoveAll(s => string.Equals(s.OwnerPluginId, ownerPluginId, StringComparison.Ordinal));
            }
        }

        if (removed > 0)
        {
            _logger.Debug($"插件 {ownerPluginId} 已注销 {removed} 个主题订阅。");
        }

        return removed;
    }

    private void RemoveTopicSubscriber(string topic, TopicSubscription subscription)
    {
        if (!_topicSubscribers.TryGetValue(topic, out var list))
        {
            return;
        }

        lock (_topicGate)
        {
            list.Remove(subscription);
        }
    }

    public async Task PublishTopicAsync(string sourcePluginId, string topic, string? payload)
    {
        _logger.Trace($"发布主题事件：{topic}（来源 {sourcePluginId}）。");
        TopicSubscription[] snapshot;
        lock (_topicGate)
        {
            snapshot = _topicSubscribers.TryGetValue(topic, out var list)
                ? list.ToArray()
                : Array.Empty<TopicSubscription>();
        }

        if (snapshot.Length > 0)
        {
            _logger.Debug($"主题 {topic} 投递给 {snapshot.Length} 个本地订阅者。");
        }

        foreach (var subscriber in snapshot)
        {
            subscriber.Handler(payload);
        }

        var envelope = PluginIpcProtocol.CreateEvent(topic, payload, sourcePluginId);
        foreach (var route in _routes.Values.OrderBy(static r => r.PluginId, StringComparer.Ordinal))
        {
            if (string.Equals(route.PluginId, sourcePluginId, StringComparison.Ordinal))
            {
                continue;
            }

            var session = route.CurrentSession;
            if (session is null)
            {
                continue;
            }

            try
            {
                await session.Connection.SendAsync(envelope, CancellationToken.None).ConfigureAwait(false);
                _logger.Trace($"主题 {topic} 已转发给远程插件 {route.PluginId}。");
            }
            catch (Exception ex) when (ex is IpcException or ObjectDisposedException)
            {
                _logger.Warn($"向插件 {route.PluginId} 转发主题 {topic} 失败：{ex.Message}");
            }
        }
    }

    public Task<PluginServiceCallResult> CallAsync(
        string callerPluginId,
        string contract,
        string operation,
        string? payload,
        CancellationToken cancellationToken) =>
        CallAsync(callerPluginId, contract, operation, payload, retryOnReconnect: false, cancellationToken);

    public async Task<PluginServiceCallResult> CallAsync(
        string callerPluginId,
        string contract,
        string operation,
        string? payload,
        bool retryOnReconnect,
        CancellationToken cancellationToken)
    {
        var key = new OperationKey(contract, operation);
        if (_operations.TryGetValue(key, out var registration))
        {
            return await InvokeLocalAsync(callerPluginId, registration, contract, operation, payload, cancellationToken)
                .ConfigureAwait(false);
        }

        RemoteRoute? connectedRoute = null;
        RemoteRoute? knownRoute = null;
        foreach (var route in _routes.Values.OrderBy(static r => r.PluginId, StringComparer.Ordinal))
        {
            if (!route.HasOperation(key))
            {
                continue;
            }

            if (route.CurrentSession is not null)
            {
                connectedRoute ??= route;
            }
            else
            {
                knownRoute ??= route;
            }
        }

        var targetRoute = connectedRoute ?? knownRoute;
        if (targetRoute is null)
        {
            var message = $"没有插件提供 {contract}.{operation}。";
            _logger.Warn(message);
            return new PluginServiceCallResult(false, Error: message, ErrorCode: "not_found");
        }

        var effectiveRetry = retryOnReconnect && targetRoute.IsIdempotent(key);
        return await CallRemoteAsync(targetRoute, callerPluginId, contract, operation, payload, effectiveRetry, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<PluginServiceCallResult> InvokeLocalAsync(
        string callerPluginId,
        OperationRegistration registration,
        string contract,
        string operation,
        string? payload,
        CancellationToken cancellationToken)
    {
        _logger.Debug($"本地服务调用：{contract}.{operation}（调用方 {callerPluginId}，提供方 {registration.OwnerPluginId}）。");
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(DefaultCallTimeout);
        try
        {
            var result = await registration.Handler(payload, timeoutCts.Token).ConfigureAwait(false);
            return new PluginServiceCallResult(true, result);
        }
        catch (OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                _logger.Warn($"服务调用已取消：{contract}.{operation}。");
                return new PluginServiceCallResult(false, Error: "服务调用已取消。", ErrorCode: "cancelled");
            }

            var timeoutMessage = $"服务调用超时：{contract}.{operation}。";
            _logger.Warn(timeoutMessage);
            return new PluginServiceCallResult(false, Error: timeoutMessage, ErrorCode: "timeout");
        }
        catch (Exception ex)
        {
            _logger.Error($"服务调用失败：{contract}.{operation}。", ex);
            return new PluginServiceCallResult(false, Error: ex.Message, ErrorCode: "error");
        }
    }

    private async Task<PluginServiceCallResult> CallRemoteAsync(
        RemoteRoute route,
        string callerPluginId,
        string contract,
        string operation,
        string? payload,
        bool retryOnReconnect,
        CancellationToken cancellationToken)
    {
        _logger.Debug(
            $"远程服务调用：{contract}.{operation}（调用方 {callerPluginId}，提供方 {route.PluginId}）。");
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(DefaultCallTimeout);
        var attempts = 0;
        try
        {
            while (true)
            {
                timeoutCts.Token.ThrowIfCancellationRequested();
                var session = route.CurrentSession;
                if (session is null)
                {
                    _logger.Debug($"插件 {route.PluginId} 当前未连接，等待重连：{contract}.{operation}。");
                    session = await route.WaitForSessionAsync(timeoutCts.Token).ConfigureAwait(false);
                }

                if (session is null)
                {
                    continue;
                }

                attempts++;
                var correlationId = Guid.NewGuid().ToString("N");
                var pending = new PendingCall(contract, operation, payload, retryOnReconnect);
                session.PendingCalls[correlationId] = pending;
                try
                {
                    var request = PluginIpcProtocol.CreateServiceCallRequest(
                        contract,
                        operation,
                        payload,
                        correlationId,
                        callerPluginId,
                        route.PluginId);
                    await session.Connection.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
                    return await pending.Completion.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
                }
                catch (RemoteCallInterruptedException ex)
                {
                    session.PendingCalls.TryRemove(correlationId, out _);
                    if (retryOnReconnect)
                    {
                        _logger.Warn(
                            $"远程服务调用在插件 {route.PluginId} 断连/重连时中断，按幂等约定重试：{contract}.{operation}（第 {attempts} 次）。");
                        continue;
                    }

                    _logger.Warn(
                        $"远程服务调用因连接中断失败：{contract}.{operation}（提供方 {route.PluginId}）：{ex.Message}");
                    return new PluginServiceCallResult(false, Error: ex.Message, ErrorCode: "transport");
                }
                catch (Exception ex) when (ex is IpcException or ObjectDisposedException)
                {
                    session.PendingCalls.TryRemove(correlationId, out _);
                    await CloseStaleSessionAsync(route, session, "插件 IPC 连接已断开，请求结果未知。")
                        .ConfigureAwait(false);
                    if (retryOnReconnect)
                    {
                        _logger.Warn(
                            $"远程服务调用发送/等待失败，按幂等约定重试：{contract}.{operation}（提供方 {route.PluginId}）：{ex.Message}");
                        continue;
                    }

                    _logger.Error(
                        $"远程服务调用失败：{contract}.{operation}（提供方 {route.PluginId}）：请求结果未知。",
                        ex);
                    return new PluginServiceCallResult(false, Error: $"插件 IPC 连接中断，请求结果未知：{ex.Message}", ErrorCode: "transport");
                }
                finally
                {
                    session.PendingCalls.TryRemove(correlationId, out _);
                }
            }
        }
        catch (OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                _logger.Warn($"远程服务调用已取消：{contract}.{operation}（提供方 {route.PluginId}）。");
                return new PluginServiceCallResult(false, Error: "服务调用已取消。", ErrorCode: "cancelled");
            }

            var timeoutMessage = $"等待插件 {route.PluginId} 重连或响应超时：{contract}.{operation}。";
            _logger.Warn(timeoutMessage);
            return new PluginServiceCallResult(false, Error: timeoutMessage, ErrorCode: "timeout");
        }
    }

    private async Task CloseStaleSessionAsync(RemoteRoute route, RemoteSession session, string reason)
    {
        if (route.TryRemoveSession(session))
        {
            session.LifetimeCts.Cancel();
            FailSessionPendingCalls(session, reason);
            try
            {
                await session.Connection.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Debug($"关闭过期插件 IPC 连接时出错：{ex.Message}");
            }
        }
    }

    private void FailSessionPendingCalls(RemoteSession session, string reason)
    {
        foreach (var pair in session.PendingCalls.ToArray())
        {
            if (session.PendingCalls.TryRemove(pair.Key, out var pending))
            {
                pending.Completion.TrySetException(new RemoteCallInterruptedException(reason));
            }
        }
    }

    public async Task HandlePluginConnectionAsync(IIpcConnection connection, CancellationToken cancellationToken)
    {
        RemoteRoute? route = null;
        RemoteSession? session = null;
        IIpcConnection? activeConnection = connection;
        IIpcConnection? controlConnection = null;
        try
        {
            var helloEnvelope = await connection.ReceiveAsync(cancellationToken).ConfigureAwait(false);
            if (helloEnvelope is null)
            {
                _logger.Warn("插件 IPC 连接在握手前关闭。");
                return;
            }

            PluginHelloPayload hello;
            try
            {
                hello = PluginIpcProtocol.ReadHelloRequest(helloEnvelope);
            }
            catch (IpcException ex)
            {
                _logger.Warn($"插件 IPC 握手消息非法：{ex.Message}");
                await TrySendAsync(
                    connection,
                    PluginIpcProtocol.CreateError(
                        new IpcErrorPayload((ex as IpcProtocolException)?.ErrorCode.ToString() ?? IpcErrorCode.InvalidMessage.ToString(), ex.Message),
                        helloEnvelope.CorrelationId)).ConfigureAwait(false);
                return;
            }

            if (!VerifyAuthToken(AuthToken, hello.AuthToken!))
            {
                _logger.Warn($"插件 {hello.PluginId} 的 IPC 握手认证失败。");
                await TrySendAsync(
                    connection,
                    PluginIpcProtocol.CreateHelloResponse(false, "插件 IPC 认证失败。", helloEnvelope.CorrelationId, hello.PluginId))
                    .ConfigureAwait(false);
                return;
            }

            var transport = hello.Transport ?? PluginIpcProtocol.TransportSocket;
            string? sharedMemoryPath = null;
            if (string.Equals(transport, PluginIpcProtocol.TransportSharedMemory, StringComparison.Ordinal))
            {
                if (_sharedMemoryDirectory is null)
                {
                    var error = "共享内存通道未配置。";
                    _logger.Warn($"插件 {hello.PluginId} 请求共享内存传输，但 Zygote 未配置共享内存目录。");
                    await TrySendAsync(
                        connection,
                        PluginIpcProtocol.CreateHelloResponse(false, error, helloEnvelope.CorrelationId, hello.PluginId))
                        .ConfigureAwait(false);
                    return;
                }

                sharedMemoryPath = Path.Combine(
                    _sharedMemoryDirectory,
                    $"plugin-{hello.PluginId}-{Guid.NewGuid():N}.smem");
                activeConnection = SharedMemoryIpcConnection.CreateServer(sharedMemoryPath);
                controlConnection = connection;
            }

            // 先发布可用 session，再发送 accepted=true。
            // 握手响应是客户端开始使用该会话的屏障；若先 ACK，客户端可能在
            // GetRemotePluginIds/服务路由可见之前继续执行，形成注册竞态。
            route = _routes.GetOrAdd(hello.PluginId, static id => new RemoteRoute(id));
            route.UpdateOperations(hello.Operations ?? Array.Empty<PluginOperationDescriptor>());
            session = new RemoteSession(activeConnection);
            var previous = route.SwapSession(session);
            if (previous is not null)
            {
                _logger.Info($"插件 {hello.PluginId} 正在重连，替换旧 IPC 连接。");
                previous.LifetimeCts.Cancel();
                FailSessionPendingCalls(previous, "插件 IPC 连接已被新的连接替换，请求结果未知。");
                try
                {
                    await previous.Connection.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.Debug($"释放插件 {hello.PluginId} 的旧 IPC 连接时出错：{ex.Message}");
                }
            }

            if (sharedMemoryPath is not null)
            {
                await connection.SendAsync(
                    PluginIpcProtocol.CreateHelloResponse(
                        true,
                        null,
                        helloEnvelope.CorrelationId,
                        hello.PluginId,
                        sharedMemoryPath),
                    cancellationToken).ConfigureAwait(false);
                _logger.Debug($"插件 {hello.PluginId} 将使用共享内存通道：{sharedMemoryPath}");
            }
            else
            {
                await connection.SendAsync(
                    PluginIpcProtocol.CreateHelloResponse(true, null, helloEnvelope.CorrelationId, hello.PluginId),
                    cancellationToken).ConfigureAwait(false);
            }

            var operations = hello.Operations ?? Array.Empty<PluginOperationDescriptor>();
            _logger.Info(
                $"插件 {hello.PluginId} 已通过 IPC 连接（{transport}），声明 {operations.Count} 个操作。");

            using var loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, session.LifetimeCts.Token);
            var controlTask = controlConnection is null
                ? Task.CompletedTask
                : MonitorSharedMemoryControlAsync(controlConnection, loopCts);
            await ReadPluginLoopAsync(route, session, loopCts.Token).ConfigureAwait(false);
            loopCts.Cancel();
            await controlTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _logger.Debug("插件 IPC 连接处理已取消。");
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Debug($"插件 IPC 连接已释放：{ex.Message}");
        }
        catch (IpcException ex)
        {
            _logger.Warn($"插件 IPC 连接中断：{ex.Message}");
        }
        finally
        {
            if (session is not null && route is not null)
            {
                session.LifetimeCts.Cancel();
                var wasCurrent = route.TryRemoveSession(session);
                FailSessionPendingCalls(session, "插件 IPC 连接已断开，请求结果未知。");
                try
                {
                    await session.Connection.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.Debug($"释放插件 {route.PluginId} 的 IPC 连接时出错：{ex.Message}");
                }

                if (wasCurrent)
                {
                    _logger.Info($"插件 {route.PluginId} 的 IPC 连接已关闭。");
                }
                else
                {
                    _logger.Debug($"插件 {route.PluginId} 的旧 IPC 连接已关闭。");
                }
            }
            else if (activeConnection is not null)
            {
                await activeConnection.DisposeAsync().ConfigureAwait(false);
            }

            if (controlConnection is not null)
            {
                await controlConnection.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task MonitorSharedMemoryControlAsync(IIpcConnection connection, CancellationTokenSource loopCts)
    {
        try
        {
            var envelope = await connection.ReceiveAsync(loopCts.Token).ConfigureAwait(false);
            if (envelope is null)
            {
                _logger.Debug("共享内存插件的控制连接已关闭。");
            }
            else
            {
                _logger.Warn($"共享内存插件在控制通道发送了意外消息：{envelope.Type}");
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex) when (ex is IpcException or ObjectDisposedException)
        {
            _logger.Debug($"共享内存插件控制连接中断：{ex.Message}");
        }

        loopCts.Cancel();
    }

    private async Task ReadPluginLoopAsync(
        RemoteRoute route,
        RemoteSession session,
        CancellationToken cancellationToken)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, session.LifetimeCts.Token);
        var token = linkedCts.Token;
        while (!token.IsCancellationRequested)
        {
            var envelope = await session.Connection.ReceiveAsync(token).ConfigureAwait(false);
            if (envelope is null)
            {
                _logger.Info($"插件 {route.PluginId} 关闭了 IPC 连接。");
                return;
            }

            switch (envelope.Type)
            {
                case PluginIpcProtocol.ServiceCallResponseType:
                    HandleServiceCallResponse(route, session, envelope);
                    break;
                case PluginIpcProtocol.ServiceCallRequestType:
                    _ = HandleRemoteServiceCallSafeAsync(route, session, envelope, token);
                    break;
                case PluginIpcProtocol.EventType:
                    await HandleRemoteEventAsync(route, envelope).ConfigureAwait(false);
                    break;
                case PluginIpcProtocol.ErrorType:
                    _logger.Warn($"插件 {route.PluginId} 返回 IPC 错误：{envelope.Payload}");
                    break;
                default:
                    _logger.Warn($"插件 {route.PluginId} 发送了未知 IPC 消息类型：{envelope.Type}");
                    break;
            }
        }
    }

    private void HandleServiceCallResponse(RemoteRoute route, RemoteSession session, IpcEnvelope envelope)
    {
        if (envelope.CorrelationId is null || !session.PendingCalls.TryRemove(envelope.CorrelationId, out var pending))
        {
            _logger.Warn($"插件 {route.PluginId} 返回了未知关联 ID 的服务调用结果：{envelope.CorrelationId ?? "<null>"}");
            return;
        }

        try
        {
            pending.Completion.TrySetResult(PluginIpcProtocol.ReadServiceCallResponse(envelope, envelope.CorrelationId));
        }
        catch (IpcException ex)
        {
            _logger.Warn($"插件 {route.PluginId} 的服务调用响应非法：{ex.Message}");
            pending.Completion.TrySetException(ex);
        }
    }

    private async Task HandleRemoteServiceCallSafeAsync(
        RemoteRoute route,
        RemoteSession session,
        IpcEnvelope envelope,
        CancellationToken cancellationToken)
    {
        try
        {
            PluginServiceCallResult result;
            try
            {
                var request = PluginIpcProtocol.ReadServiceCallRequest(envelope);
                result = await CallAsync(route.PluginId, request.Contract, request.Operation, request.Payload, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (IpcException ex)
            {
                result = new PluginServiceCallResult(
                    false,
                    Error: ex.Message,
                    ErrorCode: (ex as IpcProtocolException)?.ErrorCode.ToString() ?? IpcErrorCode.InvalidMessage.ToString());
            }

            var response = PluginIpcProtocol.CreateServiceCallResponse(
                result,
                envelope.CorrelationId,
                route.PluginId,
                envelope.Source ?? route.PluginId);
            await session.Connection.SendAsync(response, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _logger.Debug($"插件 {route.PluginId} 的远程服务调用已取消。");
        }
        catch (Exception ex) when (ex is IpcException or ObjectDisposedException)
        {
            _logger.Warn($"向插件 {route.PluginId} 返回服务调用结果失败：{ex.Message}");
        }
        catch (Exception ex)
        {
            _logger.Error($"处理插件 {route.PluginId} 的远程服务调用失败。", ex);
        }
    }

    private async Task HandleRemoteEventAsync(RemoteRoute route, IpcEnvelope envelope)
    {
        try
        {
            var payload = PluginIpcProtocol.ReadEvent(envelope);
            await PublishTopicAsync(route.PluginId, payload.Topic, payload.Payload).ConfigureAwait(false);
        }
        catch (IpcException ex)
        {
            _logger.Warn($"插件 {route.PluginId} 发送的事件非法：{ex.Message}");
        }
    }

    private async Task TrySendAsync(IIpcConnection connection, IpcEnvelope envelope)
    {
        try
        {
            await connection.SendAsync(envelope, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IpcException or ObjectDisposedException)
        {
            _logger.Warn($"发送插件 IPC 消息失败：{ex.Message}");
        }
    }

    private static bool VerifyAuthToken(string expected, string provided)
    {
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        return CryptographicOperations.FixedTimeEquals(expectedHash, providedHash);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var route in _routes.Values)
        {
            var session = route.CurrentSession;
            if (session is null)
            {
                continue;
            }

            route.TryRemoveSession(session);
            session.LifetimeCts.Cancel();
            FailSessionPendingCalls(session, "插件 IPC 通道已关闭。");
            await session.Connection.DisposeAsync().ConfigureAwait(false);
        }

        _routes.Clear();
    }

    public IReadOnlyCollection<string> GetRemotePluginIds() =>
        _routes.Values
            .Where(static r => r.CurrentSession is not null)
            .Select(static r => r.PluginId)
            .OrderBy(static id => id, StringComparer.Ordinal)
            .ToArray();

    public IReadOnlyCollection<string> GetKnownPluginIds() =>
        _routes.Keys.OrderBy(static id => id, StringComparer.Ordinal).ToArray();

    private sealed class TopicHandle : IDisposable
    {
        private readonly CommunicationHub _hub;
        private readonly string _topic;
        private readonly TopicSubscription _subscription;
        private int _disposed;

        public TopicHandle(CommunicationHub hub, string topic, TopicSubscription subscription)
        {
            _hub = hub;
            _topic = topic;
            _subscription = subscription;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _hub.RemoveTopicSubscriber(_topic, _subscription);
            }
        }
    }

    private sealed class PluginCommunication : IPluginCommunication
    {
        private readonly CommunicationHub _hub;
        private readonly string _pluginId;

        public PluginCommunication(CommunicationHub hub, string pluginId)
        {
            _hub = hub;
            _pluginId = pluginId;
        }

        public void RegisterOperation(
            string contract,
            string operation,
            Func<string?, CancellationToken, Task<string?>> handler) =>
            _hub.RegisterOperation(_pluginId, contract, operation, handler);

        public void RegisterOperation(
            string contract,
            string operation,
            Func<string?, CancellationToken, Task<string?>> handler,
            bool idempotent) =>
            _hub.RegisterOperation(_pluginId, contract, operation, handler, idempotent);

        public Task<PluginServiceCallResult> CallAsync(
            string contract,
            string operation,
            string? payload = null,
            CancellationToken cancellationToken = default) =>
            _hub.CallAsync(_pluginId, contract, operation, payload, cancellationToken);

        public Task<PluginServiceCallResult> CallAsync(
            string contract,
            string operation,
            string? payload,
            bool retryOnReconnect,
            CancellationToken cancellationToken = default) =>
            _hub.CallAsync(_pluginId, contract, operation, payload, retryOnReconnect, cancellationToken);

        public IDisposable Subscribe(string topic, Action<string?> handler) =>
            _hub.SubscribeTopic(_pluginId, topic, handler);

        public void Publish(string topic, string? payload = null)
        {
            _ = PublishObservedAsync(topic, payload);
        }

        private async Task PublishObservedAsync(string topic, string? payload)
        {
            try
            {
                await _hub.PublishTopicAsync(_pluginId, topic, payload).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _hub._logger.Error($"插件 {_pluginId} 发布主题 {topic} 失败。", ex);
            }
        }
    }
}
