using Starcloud.Plugin.Abstractions.Discovery;
using Starcloud.Plugin.Abstractions.Lifecycle;

namespace ServiceZygote.Registry;

public sealed class PluginRegistry : IPluginRegistry
{
    private readonly Dictionary<string, PluginDescriptor> _plugins = new(StringComparer.Ordinal);

    public IReadOnlyList<PluginDescriptor> All => _plugins.Values.ToArray();

    public void Add(PluginDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var id = descriptor.Manifest.Id;
        if (!_plugins.TryAdd(id, descriptor))
        {
            throw new InvalidOperationException($"插件 id 重复：{id}");
        }
    }

    public bool Remove(string pluginId) => _plugins.Remove(pluginId);

    public bool TryGet(string pluginId, out PluginDescriptor? descriptor)
    {
        var found = _plugins.TryGetValue(pluginId, out var stored);
        descriptor = stored;
        return found;
    }
}
