namespace Starcloud.Plugin.Abstractions.Lifecycle;

public interface IPlugin
{
    Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken);

    Task StartAsync(CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}
