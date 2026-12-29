using Starcloud.Zygote.Logging.Intf;

namespace Starcloud.Zygote.Logging;


public sealed class PluginLoggerAdapter : Starcloud.Plugin.Abstractions.Lifecycle.IPluginLogger
{
    private readonly IZygoteLogger _logger;
    private readonly string _prefix;

    public PluginLoggerAdapter(IZygoteLogger logger, string pluginId)
    {
        _logger = logger;
        _prefix = $"[Plugin:{pluginId}] ";
    }

    public void Trace(string message) => _logger.Trace(_prefix + message);

    public void Debug(string message) => _logger.Debug(_prefix + message);

    public void Info(string message) => _logger.Info(_prefix + message);

    public void Warn(string message) => _logger.Warn(_prefix + message);

    public void Error(string message) => _logger.Error(_prefix + message);

    public void Error(string message, Exception exception) => _logger.Error(_prefix + message, exception);
}
