using System.Reflection;
using Starcloud.Kernel.KernelConsts;
using Starcloud.Kernel.KernelFeatures;
using Starcloud.Kernel.KernelFeatures.KernelUpdate;
using Starcloud.Kernel.Supervision;

namespace Starcloud.Kernel;

public sealed record KernelStartResult(
    bool ExitForUpdate,
    StagedUpdate? StagedUpdate,
    KernelRunResult? SupervisorResult);

public sealed class KernelEntry
{
    private readonly IUpdateChecker _checker;
    private readonly IKernelUpdateInstaller _installer;
    private readonly IKernelSupervisor _supervisor;
    private readonly Func<KernelWebAddressConsts.UpdateType> _selectUpdateType;
    private readonly IPendingUpdateApplier? _pendingApplier;
    private readonly Action<string>? _log;

    public KernelEntry(
        IUpdateChecker checker,
        IKernelUpdateInstaller installer,
        IKernelSupervisor supervisor,
        Func<KernelWebAddressConsts.UpdateType>? selectUpdateType = null,
        IPendingUpdateApplier? pendingApplier = null,
        Action<string>? log = null)
    {
        _checker = checker;
        _installer = installer;
        _supervisor = supervisor;
        _selectUpdateType = selectUpdateType ?? (() => KernelWebAddressConsts.UpdateType.LATEST);
        _pendingApplier = pendingApplier;
        _log = log;
    }

    public string? LastLog { get; private set; }

    public static KernelEntry CreateDefault(string dataRoot, KernelProcessStartInfo zygoteStartInfo)
    {
        var http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(100),
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Starcloud-Launcher");
        var source = new HttpUpdateManifestSource(http);
        var checker = new CheckUpdate(source, ReadCurrentVersion);
        var store = new PendingUpdateStore(dataRoot);
        var installer = new KernelUpdateInstaller(http, store);
        Action<string> log = message => Console.Error.WriteLine($"[kernel] {message}");
        var supervisorOptions = new SupervisorOptions
        {
            ZygoteStartInfo = zygoteStartInfo,
            DiagnosticsDirectory = Path.Combine(dataRoot, "diagnostics"),
            Log = log,
        };
        var supervisor = new KernelSupervisor(
            new SystemKernelProcessFactory(),
            new FileCrashDiagnosticsCollector(["*.log", "core.*", "*.dmp"], supervisorOptions.DiagnosticsDirectory, dataRoot),
            supervisorOptions);
        var applier = new UpdateActivationCoordinator(
            store,
            Path.Combine(dataRoot, "current"),
            Path.Combine(dataRoot, "rollback"));
        return new KernelEntry(checker, installer, supervisor, null, applier, log);
    }

    public async Task<KernelStartResult> StartAsync(CancellationToken cancellationToken = default)
    {
        if (_pendingApplier is not null)
        {
            await _pendingApplier.ApplyOnStartupAsync(cancellationToken);
        }

        var updateType = _selectUpdateType();
        try
        {
            var result = await _checker.CheckAsync(updateType, cancellationToken);
            if (result.HasUpdate)
            {
                var staged = await _installer.DownloadAndStageAsync(result, cancellationToken);
                WriteLog($"已暂存重大更新 {staged.Version}，退出以应用更新");
                return new KernelStartResult(true, staged, null);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidDataException or InvalidOperationException)
        {
            WriteLog($"更新检查失败，继续启动 Zygote：{ex.Message}");
        }

        var run = await _supervisor.RunAsync(cancellationToken);
        return new KernelStartResult(false, null, run);
    }

    private static string ReadCurrentVersion()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(KernelEntry).Assembly;
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(info))
        {
            info = assembly.GetName().Version?.ToString() ?? "0.0.0";
        }
        var plus = info.IndexOf('+');
        return plus >= 0 ? info[..plus] : info;
    }

    private void WriteLog(string message)
    {
        LastLog = message;
        _log?.Invoke(message);
    }
}
