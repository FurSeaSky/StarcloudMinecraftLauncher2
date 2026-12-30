using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Zygote.Communication;
using Starcloud.Zygote.Diagnostics;
using Starcloud.Zygote.Discovery;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.enums;
using Starcloud.Zygote.Lifecycle;
using Starcloud.Zygote.Logging;
using Starcloud.Zygote.Logging.Intf;
using Starcloud.Zygote.Registry;
using Starcloud.Zygote.Resolution;

namespace Starcloud.Zygote.Bootstrap;

public sealed class ZygoteHost : IAsyncDisposable
{
    private readonly IZygoteLogger _logger;
    private readonly ZygoteOptions _options;
    private readonly PluginDiscovery _discovery;
    private readonly DependencyResolver _resolver;
    private readonly PluginRegistry _registry = new();
    private readonly ServiceRegistry _services = new();
    private readonly EventBus _events;
    private readonly CommunicationHub _hub;
    private readonly PluginLifecycleManager _lifecycle;
    private readonly List<PluginStatus> _invalidPlugins = new();
    private readonly List<PluginStatus> _statuses = new();
    private DependencyPlan _plan = DependencyPlan.Empty;
    private string _report = string.Empty;
    private int _started;

    public ZygoteHost(IZygoteLogger logger, ZygoteOptions options)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _events = new EventBus(logger);
        _hub = new CommunicationHub(logger, sharedMemoryDirectory: Path.Combine(options.DataRoot, "ipc"));
        _discovery = new PluginDiscovery(logger);
        _resolver = new DependencyResolver();
        _lifecycle = new PluginLifecycleManager(logger, _services, _events, _hub, options.DataRoot);
    }

    public CommunicationHub Hub => _hub;

    public DependencyPlan Plan => _plan;

    public string Report => _report;

    public IReadOnlyList<PluginStatus> InvalidPlugins => _invalidPlugins;

    public IReadOnlyList<PluginStatus> Statuses => _statuses;

    public void Initialize()
    {
        _logger.Info($"开始插件发现，数据目录：{_options.DataRoot}。");
        _logger.Debug($"插件目录：{( _options.PluginDirectories.Count == 0 ? "无" : string.Join(", ", _options.PluginDirectories))}");

        var discovered = _discovery.Discover(_options.PluginDirectories);
        _logger.Debug($"扫描到 {discovered.Count} 个插件目录。");

        var descriptors = new List<PluginDescriptor>();
        foreach (var item in discovered)
        {
            if (item.Manifest is null || item.Error is not null)
            {
                var id = string.IsNullOrWhiteSpace(item.Manifest?.Id)
                    ? Path.GetFileName(item.Directory)
                    : item.Manifest!.Id;
                var error = item.Error ?? "插件清单无效。";
                _logger.Warn($"插件清单无效：{item.ManifestPath}：{error}");
                _invalidPlugins.Add(new PluginStatus(id, item.Manifest?.Version, PluginState.ManifestInvalid, error));
                continue;
            }

            if (!TryResolveEntryPath(item, item.Manifest, out var entryPath, out var entryError))
            {
                _logger.Warn($"插件 {item.Manifest.Id} 入口非法：{entryError}");
                _invalidPlugins.Add(new PluginStatus(
                    item.Manifest.Id,
                    item.Manifest.Version,
                    PluginState.ManifestInvalid,
                    entryError));
                continue;
            }

            descriptors.Add(new PluginDescriptor(item.Manifest, item.Directory, entryPath));
            _logger.Debug(
                $"插件清单有效：{item.Manifest.Id} {item.Manifest.Version}，运行时 {item.Manifest.RuntimeType}。");
        }

        _plan = _resolver.Resolve(descriptors);
        _report = StartupReportBuilder.Build(_plan, _invalidPlugins);

        foreach (var blocked in _plan.Blocked)
        {
            _logger.Warn($"插件被阻断：{blocked.PluginId} [{blocked.State}] {blocked.Reason}");
        }

        foreach (var warning in _plan.Warnings)
        {
            _logger.Warn($"插件提示：{warning.PluginId} [{warning.State}] {warning.Reason}");
        }

        foreach (var descriptor in _plan.Order)
        {
            _registry.Add(descriptor);
            _logger.Info($"插件注册：{descriptor.Id} {descriptor.Manifest.Version} [{PluginState.Registered}]");
        }

        _logger.Info($"插件发现与依赖解析完成：可启动 {_plan.Order.Count} 个，阻断 {_plan.Blocked.Count} 个，无效 {_invalidPlugins.Count} 个。");
        _logger.Info("启动报告：" + Environment.NewLine + _report.TrimEnd());
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        _logger.Info($"开始按拓扑顺序启动插件，共 {_plan.Order.Count} 个。");
        foreach (var descriptor in _plan.Order)
        {
            var status = await _lifecycle.StartPluginAsync(descriptor, cancellationToken).ConfigureAwait(false);
            _statuses.Add(status);
            if (status.State == PluginState.Started)
            {
                _started++;
            }
            else
            {
                _logger.Warn($"插件启动未成功：{status.PluginId} [{status.State}] {status.Error}");
            }
        }

        _logger.Info($"插件启动完成：成功 {_started} 个，失败 {_statuses.Count - _started} 个。");
    }

    public async Task StopAllAsync(CancellationToken cancellationToken = default)
    {
        if (_statuses.Count == 0)
        {
            _logger.Debug("没有已启动的插件需要停止。");
            return;
        }

        _logger.Info("开始按逆序停止插件。");
        await _lifecycle.StopAllAsync(cancellationToken).ConfigureAwait(false);
        _logger.Info("插件停止完成。");
    }

    private bool TryResolveEntryPath(
        DiscoveredPlugin item,
        PluginManifest manifest,
        out string entryPath,
        out string? error)
    {
        entryPath = string.Empty;
        error = null;
        var pluginRoot = Path.GetFullPath(item.Directory);
        var candidate = Path.IsPathRooted(manifest.RuntimeEntry)
            ? manifest.RuntimeEntry
            : Path.Combine(pluginRoot, manifest.RuntimeEntry);
        var fullPath = Path.GetFullPath(candidate);
        if (!IsWithinRoot(pluginRoot, fullPath))
        {
            error = $"插件入口路径逃逸插件目录：{manifest.RuntimeEntry}";
            return false;
        }

        if (!TryReadLinkTarget(pluginRoot, out var rootLinkTarget))
        {
            error = $"插件入口路径无法解析：{manifest.RuntimeEntry}";
            return false;
        }

        if (rootLinkTarget is not null)
        {
            error = $"插件目录不能是符号链接：{item.Directory}";
            return false;
        }

        if (!TryResolveRealPath(pluginRoot, out var realRoot) || !TryResolveRealPath(fullPath, out var realEntry))
        {
            error = $"插件入口路径无法解析：{manifest.RuntimeEntry}";
            return false;
        }

        if (!IsWithinRoot(realRoot, realEntry))
        {
            error = $"插件入口路径通过符号链接逃逸插件目录：{manifest.RuntimeEntry}";
            return false;
        }

        if (!File.Exists(realEntry) || Directory.Exists(realEntry))
        {
            error = $"插件入口文件不存在或不是普通文件：{manifest.RuntimeEntry}";
            return false;
        }

        // 解析后返回真实路径；Initialize 到 StartAsync 之间仍存在 TOCTOU 窗口（见 ADR-0004）。
        entryPath = realEntry;
        return true;
    }

    private static bool IsWithinRoot(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        if (relative == ".")
        {
            return true;
        }

        return !Path.IsPathRooted(relative) &&
            relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
            !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static bool TryResolveRealPath(string path, out string resolved)
    {
        resolved = Path.GetFullPath(path);
        var root = Path.GetPathRoot(resolved);
        if (string.IsNullOrEmpty(root))
        {
            return false;
        }

        var remaining = SplitSegments(resolved[root.Length..]);
        var current = root;
        var hops = 0;
        while (remaining.Count > 0)
        {
            var segment = remaining[0];
            remaining.RemoveAt(0);
            var next = Path.Combine(current, segment);
            if (!TryReadLinkTarget(next, out var linkTarget))
            {
                return false;
            }

            if (linkTarget is null)
            {
                current = next;
                continue;
            }

            if (++hops > 40)
            {
                return false;
            }

            var targetPath = Path.IsPathRooted(linkTarget)
                ? Path.GetFullPath(linkTarget)
                : Path.GetFullPath(Path.Combine(current, linkTarget));
            var targetRoot = Path.GetPathRoot(targetPath);
            if (string.IsNullOrEmpty(targetRoot))
            {
                return false;
            }

            var targetSegments = SplitSegments(targetPath[targetRoot.Length..]);
            targetSegments.AddRange(remaining);
            current = targetRoot;
            remaining = targetSegments;
        }

        resolved = current;
        return true;
    }

    private static List<string> SplitSegments(string path) =>
        path.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries)
            .ToList();

    private static bool TryReadLinkTarget(string path, out string? linkTarget)
    {
        try
        {
            linkTarget = Directory.Exists(path)
                ? new DirectoryInfo(path).LinkTarget
                : new FileInfo(path).LinkTarget;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            linkTarget = null;
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _hub.DisposeAsync().ConfigureAwait(false);
        _logger.Debug("ZygoteHost 已释放。");
    }
}
