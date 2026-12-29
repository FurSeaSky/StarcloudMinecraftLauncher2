using Starcloud.Plugin.Abstractions.Lifecycle;

namespace Starcloud.Zygote.Runtime;


public sealed class LoadedPlugin : IDisposable
{
    private readonly PluginLoadContext _context;
    private int _disposed;

    internal LoadedPlugin(IPlugin plugin, PluginLoadContext context)
    {
        Plugin = plugin;
        _context = context;
    }

    public IPlugin Plugin { get; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _context.Unload();
    }
}