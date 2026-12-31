using Starcloud.KernelCore.Bootstrap;
using Starcloud.KernelCore.dto;
using Starcloud.KernelCore.Update.enums;
using Starcloud.Zygote.Contracts;
using Starcloud.Zygote.Contracts.consts;
using Starcloud.Zygote.Contracts.dto;
using Starcloud.Zygote.Contracts.enums;

namespace Starcloud.KernelCore.Update;



public sealed class KernelLauncher
{
    private readonly UpdateCoordinator _updateCoordinator;
    private readonly KernelRecovery _kernelRecovery;
    private readonly ZygoteProcessSupervisor _zygoteSupervisor;
    private readonly ZygoteStartOptions _zygoteStartOptions;
    private readonly UpdateHandoffContext _handoffContext;
    private readonly Action<string>? _log;

    public KernelLauncher(
        UpdateCoordinator updateCoordinator,
        KernelRecovery kernelRecovery,
        ZygoteProcessSupervisor zygoteSupervisor,
        ZygoteStartOptions zygoteStartOptions,
        UpdateHandoffContext handoffContext,
        Action<string>? log = null)
    {
        _updateCoordinator = updateCoordinator;
        _kernelRecovery = kernelRecovery;
        _zygoteSupervisor = zygoteSupervisor;
        _zygoteStartOptions = zygoteStartOptions;
        _handoffContext = handoffContext;
        _log = log;
    }

    public static KernelLauncher CreateDefault(
        KernelStartupOptions options,
        Action<string>? log = null,
        Action<ZygoteProcessOutputLine>? zygoteOutput = null)
    {
        var http = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.All,
        })
        {
            Timeout = TimeSpan.FromSeconds(100),
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Starcloud-Launcher");

        var verifier = new UpdateVerifier();
        var checker = new CheckUpdate(
            options.ManifestUrl,
            KernelVersion.Current,
            http,
            verifier);
        var stager = new UpdateStager(
            new UpdateDownloader(http),
            verifier,
            Path.Combine(options.DataRoot, "update", "staging"));
        var gateStore = new UpdateGateStore(options.DataRoot);
        var resultFilePath = Path.Combine(options.DataRoot, "update", "updater-result.json");
        var handoffLauncher = new UpdateHandoffLauncher(
            options.UpdaterExecutable,
            resultFilePath,
            log);
        var coordinator = new UpdateCoordinator(
            checker,
            new UpdatePolicy(),
            gateStore,
            stager,
            handoffLauncher,
            KernelVersion.Current,
            log);
        var recovery = new KernelRecovery(resultFilePath, log);

        var zygoteArguments = new List<string>(options.ZygoteLeadingArguments)
        {
            ZygoteProcessProtocol.DataRootOption,
            options.DataRoot,
            ZygoteProcessProtocol.NoLogFileOption,
        };
        var zygoteStartOptions = new ZygoteStartOptions(
            options.ZygoteExecutable,
            zygoteArguments,
            options.InstallDirectory);

        var restartExecutable = Environment.ProcessPath;
        var handoffContext = new UpdateHandoffContext(
            options.InstallDirectory,
            Path.Combine(options.DataRoot, "update", "backup"),
            string.IsNullOrWhiteSpace(restartExecutable) ? null : restartExecutable,
            options.OriginalArguments);

        return new KernelLauncher(
            coordinator,
            recovery,
            new ZygoteProcessSupervisor(zygoteOutput),
            zygoteStartOptions,
            handoffContext,
            log);
    }

    public async Task<KernelLaunchResult> RunAsync(CancellationToken cancellationToken = default)
    {
        _kernelRecovery.RecoverLastAttempt();

        UpdateCoordinatorResult gate;
        try
        {
            gate = await _updateCoordinator.RunAsync(_handoffContext, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new KernelLaunchResult(KernelRunOutcome.Cancelled, null);
        }

        switch (gate.Outcome)
        {
            case UpdateCoordinatorOutcome.HandOffToUpdater:
                _log?.Invoke("强制更新已交给独立更新器，Kernel 退出以等待文件替换。");
                return new KernelLaunchResult(KernelRunOutcome.UpdateHandoff, null);

            case UpdateCoordinatorOutcome.Blocked:
                _log?.Invoke($"更新门禁阻止启动 Zygote：{gate.Error}");
                return new KernelLaunchResult(KernelRunOutcome.BlockedByUpdateGate, gate.Error);
        }

        return await RunZygoteAsync(cancellationToken);
    }

    private async Task<KernelLaunchResult> RunZygoteAsync(CancellationToken cancellationToken)
    {
        ZygoteLaunchResult launch;
        try
        {
            launch = await _zygoteSupervisor.StartAsync(_zygoteStartOptions, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new KernelLaunchResult(KernelRunOutcome.Cancelled, null);
        }

        switch (launch.Status)
        {
            case ZygoteLaunchStatus.LaunchFailed:
                _log?.Invoke($"Zygote 启动失败：{launch.Error}");
                return new KernelLaunchResult(KernelRunOutcome.ZygoteLaunchFailed, launch.Error);

            case ZygoteLaunchStatus.StartupTimedOut:
                _log?.Invoke($"Zygote 启动超时：{launch.Error}");
                return new KernelLaunchResult(KernelRunOutcome.ZygoteStartupTimedOut, launch.Error);

            case ZygoteLaunchStatus.ExitedBeforeReady:
                _log?.Invoke($"Zygote 在就绪前退出：{launch.Error}");
                return new KernelLaunchResult(KernelRunOutcome.ZygoteExitedUnexpectedly, launch.Error);

            case ZygoteLaunchStatus.HandshakeFailed:
                _log?.Invoke($"Zygote IPC 握手失败：{launch.Error}");
                return new KernelLaunchResult(KernelRunOutcome.ZygoteLaunchFailed, launch.Error);
        }

        var handle = launch.Handle!;
        await using (handle)
        {
            try
            {
                await handle.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                handle.Kill();
                return new KernelLaunchResult(KernelRunOutcome.Cancelled, null);
            }

            var exitCode = handle.ExitCode;
            if (exitCode != 0)
            {
                var error = $"Zygote 意外退出，退出码 {exitCode}。";
                _log?.Invoke(error);
                return new KernelLaunchResult(KernelRunOutcome.ZygoteExitedUnexpectedly, error);
            }

            _log?.Invoke("Zygote 已正常退出。");
            return new KernelLaunchResult(KernelRunOutcome.ZygoteExitedNormally, null);
        }
    }
}
