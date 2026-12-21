using Starcloud.Plugin.Abstractions.Discovery;
using Starcloud.Plugin.Abstractions.Manifest;

namespace ServiceZygote.Discovery;

public sealed class PluginDiscovery(IPluginManifestReader reader) : IPluginDiscovery
{
    private readonly IPluginManifestReader _reader = reader;

    public IReadOnlyList<DiscoveredPlugin> Discover(IEnumerable<string> pluginDirectories)
    {
        var results = new List<DiscoveredPlugin>();
        if (pluginDirectories is null)
        {
            return results;
        }

        foreach (var root in pluginDirectories)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                continue;
            }

            var directories = Directory.EnumerateDirectories(root)
                .OrderBy(d => d, StringComparer.Ordinal)
                .ToArray();
            foreach (var directory in directories)
            {
                var manifestPath = Path.Combine(directory, Manifest.PluginManifestReader.ManifestFileName);
                if (!File.Exists(manifestPath))
                {
                    continue;
                }

                if (_reader.TryRead(manifestPath, out var manifest, out var error))
                {
                    results.Add(new DiscoveredPlugin(manifestPath, directory, manifest, null));
                }
                else
                {
                    results.Add(new DiscoveredPlugin(manifestPath, directory, null, error));
                }
            }
        }

        return results;
    }
}
