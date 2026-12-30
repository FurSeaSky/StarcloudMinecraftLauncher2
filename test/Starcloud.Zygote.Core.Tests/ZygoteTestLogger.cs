using Starcloud.Logger.@enum;
using Starcloud.Zygote.Logging;
using Starcloud.Zygote.Logging.Intf;

namespace Starcloud.Zygote.Core.Tests;

internal sealed class ZygoteTestLogger : IZygoteLogger
{
    private readonly List<(LogLevel Level, string Message)> _entries = new();

    public IReadOnlyList<(LogLevel Level, string Message)> Entries => _entries;

    public void Trace(string message) => _entries.Add((LogLevel.Trace, message));

    public void Debug(string message) => _entries.Add((LogLevel.Debug, message));

    public void Info(string message) => _entries.Add((LogLevel.Info, message));

    public void Warn(string message) => _entries.Add((LogLevel.Warn, message));

    public void Error(string message) => _entries.Add((LogLevel.Error, message));

    public void Error(string message, Exception exception) =>
        _entries.Add((LogLevel.Error, $"{message} {exception.Message}"));
}
