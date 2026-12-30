using Starcloud.Zygote.dto;
using Starcloud.Zygote.Logging;
using Starcloud.Zygote.Logging.Intf;

namespace Starcloud.Zygote.Discovery;

public sealed class PluginDiscovery
{
    private readonly IZygoteLogger _logger;

    public PluginDiscovery(IZygoteLogger logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<DiscoveredPlugin> Discover(IEnumerable<string> pluginDirectories)
    {
        ArgumentNullException.ThrowIfNull(pluginDirectories);

        var results = new List<DiscoveredPlugin>();
        foreach (var root in pluginDirectories)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                _logger.Warn("忽略空的插件目录配置。");
                continue;
            }

            var directory = Path.GetFullPath(root);
            if (!Directory.Exists(directory))
            {
                _logger.Debug($"插件目录不存在，跳过：{directory}");
                continue;
            }

            _logger.Debug($"扫描插件目录：{directory}");
            var subdirectories = Directory.EnumerateDirectories(directory)
                .OrderBy(static path => path, StringComparer.Ordinal);
            foreach (var pluginDirectory in subdirectories)
            {
                var manifestPath = Path.Combine(pluginDirectory, Manifest.ZygoteManifestReader.ManifestFileName);
                if (!File.Exists(manifestPath))
                {
                    _logger.Debug($"跳过不含 plugin.json 的目录：{pluginDirectory}");
                    continue;
                }

                _logger.Debug($"发现插件清单：{manifestPath}");
                var read = Manifest.ZygoteManifestReader.Read(manifestPath);
                var error = read.Errors.Count == 0 ? null : string.Join("；", read.Errors);
                results.Add(new DiscoveredPlugin(manifestPath, pluginDirectory, read.Manifest, error));
            }
        }

        return results;
    }
}
