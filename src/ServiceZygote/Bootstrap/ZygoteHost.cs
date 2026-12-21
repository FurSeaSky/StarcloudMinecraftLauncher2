using ServiceZygote.Communication;
using Starcloud.Plugin.Abstractions.Communication;
using ServiceZygote.Diagnostics;
using ServiceZygote.Discovery;
using ServiceZygote.Lifecycle;
using ServiceZygote.Manifest;
using ServiceZygote.Registry;
using ServiceZygote.Resolution;
using ServiceZygote.Runtime;
using Starcloud.Plugin.Abstractions.Diagnostics;
using Starcloud.Plugin.Abstractions.Runtime;
using Starcloud.Plugin.Abstractions.Discovery;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Resolution;

namespace ServiceZygote.Bootstrap;

public sealed record ZygoteOptions
{
    public IReadOnlyList<string> PluginDirectories { get; init; } = [];
    public string DataRoot { get; init; } = Path.Combine(Path.GetTempPath(), "starcloud-zygote");
    public Action<string, string>? Log { get; init; }
    public IPluginRuntimeRegistry? RuntimeRegistry { get; init; }
}

public sealed record ZygoteStartResult(
    DependencyPlan Plan,
    string Report,
    IReadOnlyList<PluginStatus> Statuses,
    IReadOnlyList<ResolutionIssue> InvalidPlugins);

public sealed class ZygoteHost
{
    private readonly ZygoteOptions _options;
    private readonly IPluginDiscovery _discovery;
    private readonly IManifestValidator _manifestValidator;
    private readonly PluginRegistry _registry;
    private readonly IDependencyResolver _resolver;
    private readonly PluginLifecycleManager _lifecycle;
    private readonly IStartupReportBuilder _reports;
    private readonly List<ResolutionIssue> _invalid = [];
    private readonly List<PluginStatus> _invalidStatuses = [];

    public ZygoteHost(
        ZygoteOptions options,
        IPluginDiscovery? discovery = null,
        IManifestValidator? manifestValidator = null,
        IDependencyResolver? resolver = null,
        IStartupReportBuilder? reports = null,
        ServiceRegistry? services = null,
        EventBus? events = null,
        IPluginRuntimeRegistry? runtimes = null)
    {
        _options = options;
        _discovery = discovery ?? new PluginDiscovery(new PluginManifestReader());
        _manifestValidator = manifestValidator ?? new ManifestValidator();
        _registry = new PluginRegistry();
        _resolver = resolver ?? new DependencyResolver();
        _reports = reports ?? new StartupReportBuilder();
        var serviceRegistry = services ?? new ServiceRegistry();
        var eventBus = events ?? new EventBus();
        var runtimeRegistry = runtimes ?? options.RuntimeRegistry ?? CreateDefaultRuntimes();
        RuntimeRegistry = runtimeRegistry;
        _lifecycle = new PluginLifecycleManager(runtimeRegistry, serviceRegistry, eventBus, options.DataRoot, options.Log);
        Services = serviceRegistry;
        Events = eventBus;
        Communication = new CommunicationHub();
        serviceRegistry.Register<ICommunicationHub>(Communication);
    }

    private static RuntimeRegistry CreateDefaultRuntimes()
    {
        var registry = new RuntimeRegistry();
        registry.Register(new DotNetRuntimeAdapter());
        registry.Register(new DotNetRuntimeAdapter(PluginRuntimeType.Frontend));
        return registry;
    }

    public PluginRegistry Registry => _registry;
    public ServiceRegistry Services { get; }
    public EventBus Events { get; }
    public IPluginRuntimeRegistry RuntimeRegistry { get; }
    public CommunicationHub Communication { get; }

    public ZygoteStartResult Initialize()
    {
        foreach (var discovered in _discovery.Discover(_options.PluginDirectories))
        {
            if (!discovered.Succeeded || discovered.Manifest is null)
            {
                RecordInvalid(discovered.ManifestPath, discovered.Error ?? "插件清单读取失败");
                continue;
            }

            var issues = _manifestValidator.Validate(discovered.Manifest);
            if (issues.Count > 0)
            {
                RecordInvalid(discovered.ManifestPath, string.Join("；", issues.Select(i => $"{i.Field}: {i.Message}")));
                continue;
            }

            var descriptor = new PluginDescriptor(
                discovered.Manifest,
                discovered.Directory,
                ResolveEntryPath(discovered.Directory, discovered.Manifest));
            if (_registry.TryGet(descriptor.Manifest.Id, out _))
            {
                RecordInvalid(discovered.ManifestPath, $"插件 id 重复：{descriptor.Manifest.Id}");
                continue;
            }
            _registry.Add(descriptor);
        }

        var plan = _resolver.Resolve(_registry.All);
        return new ZygoteStartResult(plan, _reports.Build(plan), _invalidStatuses.ToArray(), _invalid.ToArray());
    }

    public async Task<ZygoteStartResult> StartAsync(CancellationToken cancellationToken = default)
    {
        var result = Initialize();
        foreach (var descriptor in result.Plan.Order)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            await _lifecycle.StartPluginAsync(descriptor, cancellationToken).ConfigureAwait(false);
        }
        return result with { Statuses = _invalidStatuses.Concat(_lifecycle.Snapshot()).ToArray() };
    }

    public async Task StopAllAsync(CancellationToken cancellationToken = default)
    {
        foreach (var status in _lifecycle.Snapshot().Reverse())
        {
            await _lifecycle.StopPluginAsync(status.Descriptor.Manifest.Id, cancellationToken).ConfigureAwait(false);
        }
    }

    public IReadOnlyList<PluginStatus> Snapshot() => _lifecycle.Snapshot();

    private static string ResolveEntryPath(string directory, PluginManifest manifest) =>
        Path.IsPathRooted(manifest.RuntimeEntry) ? manifest.RuntimeEntry : Path.Combine(directory, manifest.RuntimeEntry);

    private void RecordInvalid(string path, string error)
    {
        var id = Path.GetFileName(Path.GetDirectoryName(path)) ?? path;
        _invalid.Add(new ResolutionIssue(id, error, PluginState.ManifestInvalid));
        var manifest = new PluginManifest
        {
            Id = id,
            Name = id,
            Version = "0.0.0",
            RuntimeType = PluginRuntimeType.DotNet,
            RuntimeEntry = "",
        };
        _invalidStatuses.Add(new PluginStatus(new PluginDescriptor(manifest, Path.GetDirectoryName(path) ?? path, ""), PluginState.ManifestInvalid, error));
    }
}
