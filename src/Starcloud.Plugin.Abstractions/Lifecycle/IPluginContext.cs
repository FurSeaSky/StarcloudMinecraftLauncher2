using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.Abstractions.Events;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Services;

namespace Starcloud.Plugin.Abstractions.Lifecycle;

public interface IPluginContext
{
    PluginManifest Manifest { get; }

    IServiceRegistry Services { get; }

    IEventBus Events { get; }

    IPluginCommunication Communication { get; }

    IPluginLogger Log { get; }

    IPluginPaths Paths { get; }

    IReadOnlyCollection<string> Permissions { get; }
}
