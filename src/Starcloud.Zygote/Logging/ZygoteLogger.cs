using Starcloud.Logger.@enum;
using Starcloud.Zygote.Logging.Intf;
using Logger = Starcloud.Logger.Logger;

namespace Starcloud.Zygote.Logging;

public sealed class ZygoteLogger : IZygoteLogger
{
    private readonly Action<LogLevel, string, Exception?> _sink;

    public ZygoteLogger(Action<LogLevel, string, Exception?> sink)
    {
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
    }

    public static ZygoteLogger Create(Starcloud.Logger.Logger logger, string component)
    {
        ArgumentNullException.ThrowIfNull(logger);
        return new ZygoteLogger((level, message, exception) =>
        {
            var text = $"[{component}] {message}";
            switch (level)
            {
                case LogLevel.Trace:
                    if (exception is null) logger.Trace(text); else logger.Trace(text, exception);
                    break;
                case LogLevel.Debug:
                    if (exception is null) logger.Debug(text); else logger.Debug(text, exception);
                    break;
                case LogLevel.Info:
                    if (exception is null) logger.Info(text); else logger.Info(text, exception);
                    break;
                case LogLevel.Warn:
                    if (exception is null) logger.Warn(text); else logger.Warn(text, exception);
                    break;
                case LogLevel.Error:
                    if (exception is null) logger.Error(text); else logger.Error(text, exception);
                    break;
                default:
                    if (exception is null) logger.Fatal(text); else logger.Fatal(text, exception);
                    break;
            }
        });
    }

    public void Trace(string message) => _sink(LogLevel.Trace, message, null);

    public void Debug(string message) => _sink(LogLevel.Debug, message, null);

    public void Info(string message) => _sink(LogLevel.Info, message, null);

    public void Warn(string message) => _sink(LogLevel.Warn, message, null);

    public void Error(string message) => _sink(LogLevel.Error, message, null);

    public void Error(string message, Exception exception) => _sink(LogLevel.Error, message, exception);
}
