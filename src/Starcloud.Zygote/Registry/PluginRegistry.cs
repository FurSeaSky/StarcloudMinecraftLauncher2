using Starcloud.Zygote.dto;

namespace Starcloud.Zygote.Registry;

public sealed class PluginRegistry
{
    private readonly Dictionary<string, PluginDescriptor> _plugins = new(StringComparer.Ordinal);

    public IReadOnlyCollection<PluginDescriptor> All => _plugins.Values.ToArray();

    public int Count => _plugins.Count;

    public bool Add(PluginDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return _plugins.TryAdd(descriptor.Id, descriptor);
    }

    public bool Remove(string pluginId) => _plugins.Remove(pluginId);

    public bool TryGet(string pluginId, out PluginDescriptor? descriptor) =>
        _plugins.TryGetValue(pluginId, out descriptor);

    public bool Contains(string pluginId) => _plugins.ContainsKey(pluginId);
}
