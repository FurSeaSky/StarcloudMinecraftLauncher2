using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.BasePlugin;

namespace Starcloud.Zygote.Core.Tests.HelperPlugin;

public interface IHelperGreeting
{
    string Greet(string name);
}

public sealed class HelperPlugin : BasePlugin
{
    protected override Task OnInitializeAsync(IPluginContext context, CancellationToken cancellationToken)
    {
        Logger.Info("HelperPlugin 初始化。");
        context.Services.Register<IHelperGreeting>(new HelperGreeting());
        context.Communication.RegisterOperation(
            "helper.greeting",
            "greet",
            (payload, _) => Task.FromResult<string?>(payload));
        return Task.CompletedTask;
    }

    protected override Task OnStartAsync(CancellationToken cancellationToken)
    {
        Logger.Info("HelperPlugin 启动。");
        return Task.CompletedTask;
    }

    protected override Task OnStopAsync(CancellationToken cancellationToken)
    {
        Logger.Info("HelperPlugin 停止。");
        return Task.CompletedTask;
    }

    private sealed class HelperGreeting : IHelperGreeting
    {
        public string Greet(string name) => $"hello {name}";
    }
}

public static class HelperManifest
{
    public static PluginManifest Create(string id = "helper-plugin", string version = "1.0.0") => new()
    {
        Id = id,
        Name = "Helper Plugin",
        Version = version,
        RuntimeEntry = "Starcloud.Zygote.Core.Tests.HelperPlugin.dll",
        Permissions = Array.Empty<string>(),
    };
}
