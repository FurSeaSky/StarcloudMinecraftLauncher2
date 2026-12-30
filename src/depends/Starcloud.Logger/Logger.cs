using System.Text;
using System.Threading.Channels;
using Starcloud.Logger.dto;
using Starcloud.Logger.@enum;

namespace Starcloud.Logger;


public sealed class Logger : IAsyncDisposable
{
    private static readonly Lazy<Logger> _instance =
        new(() => new Logger());

    public static Logger Instance => _instance.Value;

    private readonly Channel<LogEntry> _queue;
    private readonly Task _worker;

    private readonly object _sync = new();
    private readonly object _consoleSync = new();

    private LoggerOptions _options = new();

    private bool _disposed;
    private Task? _disposeTask;

    private sealed record LogEntry(
        DateTime Timestamp,
        string Message,
        string LogDirectory,
        TaskCompletionSource<bool>? Completion = null
    );

    private Logger()
    {
        _queue = Channel.CreateUnbounded<LogEntry>(
            new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            });

        _worker = ProcessQueueAsync();
    }

    /// <summary>
    /// 配置日志系统
    /// </summary>
    public void Configure(LoggerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        lock (_sync)
        {
            ThrowIfDisposed();

            _options = options with
            {
                LogDirectory = Path.GetFullPath(options.LogDirectory)
            };
        }
    }

    /// <summary>
    /// 获取当前配置
    /// </summary>
    public LoggerOptions Options
    {
        get
        {
            lock (_sync)
                return _options;
        }
    }

    /// <summary>
    /// 提交日志
    /// </summary>
    public void Log(
        LogLevel level,
        string message,
        Exception? exception = null)
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            var options = _options;

            // 日志等级过滤
            if (level < options.MinimumLevel ||
                options.MinimumLevel == LogLevel.None)
                return;

            var timestamp = DateTime.Now;

            // 记录完整异常信息
            if (exception != null)
                message += Environment.NewLine + exception;

            var formatted = FormatLog(level, message, timestamp);
            EmitLocked(options, timestamp, formatted);
        }
    }

    /// <summary>
    /// 提交已格式化的原始日志行（不追加级别与时间前缀），用于转发其他进程的输出。
    /// </summary>
    public void LogRaw(LogLevel level, string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        lock (_sync)
        {
            if (_disposed)
                return;

            var options = _options;
            if (level < options.MinimumLevel ||
                options.MinimumLevel == LogLevel.None)
                return;

            EmitLocked(options, DateTime.Now, message);
        }
    }

    private void EmitLocked(LoggerOptions options, DateTime timestamp, string formatted)
    {
        // 控制台输出
        if (options.WriteToConsole)
        {
            lock (_consoleSync)
                Console.WriteLine(formatted);
        }

        // 提交文件写入队列
        if (options.WriteToFile)
        {
            var entry = new LogEntry(
                timestamp,
                formatted,
                options.LogDirectory
            );

            if (!_queue.Writer.TryWrite(entry))
            {
                lock (_consoleSync)
                {
                    Console.Error.WriteLine(
                        "[LOGGER] Failed to enqueue log."
                    );
                }
            }
        }
    }

    /// <summary>
    /// 格式化日志
    /// </summary>
    private static string FormatLog(
        LogLevel level,
        string message,
        DateTime timestamp)
    {
        return $"[{level.ToString().ToUpperInvariant()}]" +
               $"-[{timestamp:yyyy-MM-dd HH:mm:ss.fff}] " +
               message;
    }

    // 日志接口

    public void Trace(string message) =>
        Log(LogLevel.Trace, message);

    public void Debug(string message) =>
        Log(LogLevel.Debug, message);

    public void Info(string message) =>
        Log(LogLevel.Info, message);

    public void Warn(string message) =>
        Log(LogLevel.Warn, message);

    public void Error(string message) =>
        Log(LogLevel.Error, message);

    public void Fatal(string message) =>
        Log(LogLevel.Fatal, message);

    // 异常接口

    public void Trace(string message, Exception exception) =>
        Log(LogLevel.Trace, message, exception);

    public void Debug(string message, Exception exception) =>
        Log(LogLevel.Debug, message, exception);

    public void Info(string message, Exception exception) =>
        Log(LogLevel.Info, message, exception);

    public void Warn(string message, Exception exception) =>
        Log(LogLevel.Warn, message, exception);

    public void Error(string message, Exception exception) =>
        Log(LogLevel.Error, message, exception);

    public void Fatal(string message, Exception exception) =>
        Log(LogLevel.Fatal, message, exception);

    /// <summary>
    /// 后台异步消费者
    /// </summary>
    private async Task ProcessQueueAsync()
    {
        await foreach (var entry in _queue.Reader.ReadAllAsync())
        {
            // Flush 标记：前面的日志已经全部处理
            if (entry.Completion != null)
            {
                entry.Completion.TrySetResult(true);
                continue;
            }

            try
            {
                Directory.CreateDirectory(entry.LogDirectory);

                // 按日志发生日期分割
                var filePath = Path.Combine(
                    entry.LogDirectory,
                    $"{entry.Timestamp:yyyy-MM-dd}.log"
                );

                await File.AppendAllTextAsync(
                    filePath,
                    entry.Message + Environment.NewLine,
                    new UTF8Encoding(false)
                );
            }
            catch (Exception ex)
            {
                // 不通过 Logger 自身记录错误，避免递归
                lock (_consoleSync)
                {
                    Console.Error.WriteLine(
                        $"[LOGGER] File write failed: {ex}"
                    );
                }
            }
        }
    }

    /// <summary>
    /// 等待队列中的日志全部处理完毕
    /// </summary>
    public async Task FlushAsync()
    {
        TaskCompletionSource<bool> completion = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        lock (_sync)
        {
            ThrowIfDisposed();

            if (!_queue.Writer.TryWrite(
                new LogEntry(
                    DateTime.Now,
                    string.Empty,
                    string.Empty,
                    completion
                )))
            {
                throw new InvalidOperationException(
                    "Failed to enqueue flush request."
                );
            }
        }

        await completion.Task;
    }

    /// <summary>
    /// 优雅关闭
    /// </summary>
    public ValueTask DisposeAsync()
    {
        lock (_sync)
        {
            if (_disposeTask == null)
            {
                _disposed = true;
                _queue.Writer.TryComplete();
                _disposeTask = _worker;
            }

            return new ValueTask(_disposeTask);
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
