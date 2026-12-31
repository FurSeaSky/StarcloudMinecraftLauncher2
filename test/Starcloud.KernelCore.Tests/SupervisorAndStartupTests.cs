using Starcloud.KernelCore.Bootstrap;
using Starcloud.KernelCore.Bootstrap.enums;
using Starcloud.KernelCore.Update;
using Starcloud.KernelCore.Update.consts;
using Starcloud.KernelCore.Update.enums;
using Starcloud.Updater.Contracts;
using Starcloud.Updater.Contracts.dto;
using Starcloud.Zygote.Contracts;
using Starcloud.Zygote.Contracts.enums;
using Xunit;
using static Starcloud.KernelCore.Tests.UpdateManifestTestHelper;

namespace Starcloud.KernelCore.Tests;

public sealed class ZygoteProcessSupervisorTests
{
    [Fact]
    public async Task StartAsync_ReportsLaunchFailedForMissingExecutable()
    {
        var supervisor = new ZygoteProcessSupervisor();
        var result = await supervisor.StartAsync(
            new ZygoteStartOptions(Path.Combine(Path.GetTempPath(), "starcloud-missing-zygote-" + Guid.NewGuid().ToString("N")), Array.Empty<string>()));

        Assert.Equal(ZygoteLaunchStatus.LaunchFailed, result.Status);
        Assert.Null(result.Handle);
    }

    [Fact]
    public async Task StartAsync_ReportsLaunchFailedForEmptyExecutablePath()
    {
        var supervisor = new ZygoteProcessSupervisor();
        var result = await supervisor.StartAsync(
            new ZygoteStartOptions("", Array.Empty<string>()));

        Assert.Equal(ZygoteLaunchStatus.LaunchFailed, result.Status);
    }

    [Fact]
    public async Task StartAsync_ReportsExitedBeforeReadyWithExitCodeAndStderr()
    {
        var supervisor = new ZygoteProcessSupervisor();
        var result = await supervisor.StartAsync(new ZygoteStartOptions(
            HelperExecutablePath(),
            HelperArguments("exit-before-ready"),
            StartupTimeout: TimeSpan.FromSeconds(5)));

        Assert.Equal(ZygoteLaunchStatus.ExitedBeforeReady, result.Status);
        Assert.Equal(3, result.ExitCode);
        Assert.Contains("boom", result.Error);
        Assert.Null(result.Handle);
    }

    [Fact]
    public async Task StartAsync_CallbackFailureDoesNotStopPipeDrainOrBlockChildProcess()
    {
        var callbackCount = 0;
        var supervisor = new ZygoteProcessSupervisor(_ =>
        {
            Interlocked.Increment(ref callbackCount);
            throw new InvalidOperationException("simulated log sink failure");
        });

        var result = await supervisor.StartAsync(new ZygoteStartOptions(
            HelperExecutablePath(),
            HelperArguments("callback-throws"),
            StartupTimeout: TimeSpan.FromSeconds(10)));

        Assert.Equal(ZygoteLaunchStatus.ExitedBeforeReady, result.Status);
        Assert.Equal(4, result.ExitCode);
        Assert.Contains("callback-throws-completed", result.Error);
        Assert.True(Volatile.Read(ref callbackCount) >= 20_000);
        Assert.Null(result.Handle);
    }

    [Fact]
    public async Task StartAsync_ForwardsStdoutAndStderrLines()
    {
        var lines = new List<Starcloud.Zygote.Contracts.dto.ZygoteProcessOutputLine>();
        var supervisor = new ZygoteProcessSupervisor(line =>
        {
            lock (lines)
            {
                lines.Add(line);
            }
        });
        var result = await supervisor.StartAsync(new ZygoteStartOptions(
            HelperExecutablePath(),
            HelperArguments("exit-before-ready"),
            StartupTimeout: TimeSpan.FromSeconds(5)));

        Assert.Equal(ZygoteLaunchStatus.ExitedBeforeReady, result.Status);
        lock (lines)
        {
            Assert.Contains(lines, line => line.Text == "stdout-before-ready" && !line.IsStandardError);
            Assert.Contains(lines, line => line.Text == "boom" && line.IsStandardError);
        }
    }

    [Fact]
    public async Task StartAsync_ReportsStartupTimedOutAndKillsProcess()
    {
        var supervisor = new ZygoteProcessSupervisor();
        var result = await supervisor.StartAsync(new ZygoteStartOptions(
            HelperExecutablePath(),
            HelperArguments("never-ready"),
            StartupTimeout: TimeSpan.FromMilliseconds(300)));

        Assert.Equal(ZygoteLaunchStatus.StartupTimedOut, result.Status);
        Assert.Null(result.Handle);
    }

    [Fact]
    public async Task StartAsync_ReturnsRunningHandleOnceReadyAndReportsExitCode()
    {
        var supervisor = new ZygoteProcessSupervisor();
        var result = await supervisor.StartAsync(new ZygoteStartOptions(
            HelperExecutablePath(),
            HelperArguments("crash-after-ready"),
            StartupTimeout: TimeSpan.FromSeconds(5)));

        Assert.Equal(ZygoteLaunchStatus.Running, result.Status);
        Assert.NotNull(result.Handle);
        await using var handle = result.Handle!;
        await handle.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);
        Assert.Equal(7, handle.ExitCode);
    }

    [Fact]
    public async Task StartAsync_ReportsHandshakeFailedForInvalidHandshakeResponse()
    {
        var supervisor = new ZygoteProcessSupervisor();
        var result = await supervisor.StartAsync(new ZygoteStartOptions(
            HelperExecutablePath(),
            HelperArguments("bad-handshake"),
            StartupTimeout: TimeSpan.FromSeconds(5)));

        Assert.Equal(ZygoteLaunchStatus.HandshakeFailed, result.Status);
        Assert.Null(result.Handle);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task StartAsync_PropagatesExternalCancellationAndKillsProcess()
    {
        var supervisor = new ZygoteProcessSupervisor();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            supervisor.StartAsync(
                new ZygoteStartOptions(
                    HelperExecutablePath(),
                    HelperArguments("never-ready"),
                    StartupTimeout: TimeSpan.FromSeconds(30)),
                cts.Token));
    }
}

public sealed class KernelStartupOptionsTests
{
    [Fact]
    public void Resolve_UsesDefaultsUnderBaseDirectory()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "starcloud-opts-" + Guid.NewGuid().ToString("N"));
        var options = KernelStartupOptions.Resolve(Array.Empty<string>(), baseDirectory, null, null, null);

        Assert.Equal(Path.Combine(baseDirectory, "data"), options.DataRoot);
        Assert.Equal(ReleaseChannel.Release, options.Channel);
        Assert.Equal("https://starcloudfur.cn/downloads/latest.json", options.ManifestUrl);
        Assert.Equal(Path.GetFullPath(baseDirectory), options.InstallDirectory);
        Assert.Equal(Array.Empty<string>(), options.OriginalArguments);
    }

    [Fact]
    public void Resolve_AppliesCommandLineOptions()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "starcloud-opts-" + Guid.NewGuid().ToString("N"));
        var dataRoot = Path.Combine(baseDirectory, "custom-data");
        var args = new[]
        {
            "--data-root", dataRoot,
            "--channel", "beta",
            "--zygote", Path.Combine(baseDirectory, "my-zygote"),
            "--updater", Path.Combine(baseDirectory, "my-updater"),
        };

        var options = KernelStartupOptions.Resolve(args, baseDirectory, null, null, null);

        Assert.Equal(Path.GetFullPath(dataRoot), options.DataRoot);
        Assert.Equal(ReleaseChannel.Beta, options.Channel);
        Assert.Equal("https://starcloudfur.cn/downloads/latest-beta.json", options.ManifestUrl);
        Assert.Equal(Path.Combine(baseDirectory, "my-zygote"), options.ZygoteExecutable);
        Assert.Equal(Path.Combine(baseDirectory, "my-updater"), options.UpdaterExecutable);
        Assert.Equal(args, options.OriginalArguments);
    }

    [Theory]
    [InlineData("release", ReleaseChannel.Release)]
    [InlineData("latest", ReleaseChannel.Release)]
    [InlineData("public-beta", ReleaseChannel.PublicBeta)]
    [InlineData("latest-public-beta", ReleaseChannel.PublicBeta)]
    [InlineData("beta", ReleaseChannel.Beta)]
    [InlineData("alpha", ReleaseChannel.Alpha)]
    [InlineData("prealpha", ReleaseChannel.PreAlpha)]
    public void TryParseChannel_MapsAliases(string value, ReleaseChannel expected)
    {
        Assert.True(KernelStartupOptions.TryParseChannel(value, out var channel));
        Assert.Equal(expected, channel);
    }

    [Fact]
    public void Resolve_RejectsUnknownOptionMissingValueAndUnknownChannel()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "starcloud-opts-" + Guid.NewGuid().ToString("N"));
        Assert.Throws<ArgumentException>(() =>
            KernelStartupOptions.Resolve(new[] { "--bogus" }, baseDirectory));
        Assert.Throws<ArgumentException>(() =>
            KernelStartupOptions.Resolve(new[] { "--data-root" }, baseDirectory));
        Assert.Throws<ArgumentException>(() =>
            KernelStartupOptions.Resolve(new[] { "--channel", "nightly" }, baseDirectory));
    }

    [Fact]
    public void Resolve_UsesEnvironmentFallbacks()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "starcloud-opts-" + Guid.NewGuid().ToString("N"));
        var dataRoot = Path.Combine(baseDirectory, "env-data");
        var zygote = Path.Combine(baseDirectory, "env-zygote");
        var updater = Path.Combine(baseDirectory, "env-updater");

        var options = KernelStartupOptions.Resolve(
            Array.Empty<string>(),
            baseDirectory,
            dataRoot,
            zygote,
            updater);

        Assert.Equal(Path.GetFullPath(dataRoot), options.DataRoot);
        Assert.Equal(zygote, options.ZygoteExecutable);
        Assert.Equal(updater, options.UpdaterExecutable);
    }

    [Fact]
    public void Resolve_UsesDotnetHostForDllExecutables()
    {
        var baseDirectory = Path.Combine(Path.GetTempPath(), "starcloud-opts-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(baseDirectory);
        try
        {
            var dll = Path.Combine(baseDirectory, "Zygote.dll");
            File.WriteAllText(dll, "placeholder");
            var options = KernelStartupOptions.Resolve(
                new[] { "--zygote", dll },
                baseDirectory,
                null,
                null,
                null);

            Assert.Equal(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet", options.ZygoteExecutable);
            Assert.Equal(new[] { dll }, options.ZygoteLeadingArguments);
        }
        finally
        {
            Directory.Delete(baseDirectory, recursive: true);
        }
    }
}

public sealed class KernelVersionAndRecoveryTests
{
    [Fact]
    public void CurrentVersion_IsParseableSemanticVersion()
    {
        Assert.True(Version.TryParse(KernelVersion.Current, out _));
    }

    [Fact]
    public void RecoverLastAttempt_ConsumesResultFileAndReportsFailures()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-recover-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "updater-result.json");
            var logs = new List<string>();
            var recovery = new KernelRecovery(path, logs.Add);

            Assert.Null(recovery.RecoverLastAttempt());

            UpdaterResultFile.Write(path, new UpdaterResult(false, "copy failed", false, null));
            var failed = recovery.RecoverLastAttempt();
            Assert.NotNull(failed);
            Assert.False(failed!.Applied);
            Assert.Contains(logs, line => line.Contains("copy failed"));
            Assert.False(File.Exists(path));

            File.WriteAllText(path, "not-json");
            Assert.Null(recovery.RecoverLastAttempt());
            Assert.False(File.Exists(path));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}

public sealed class KernelLauncherOutcomeTests
{
    [Fact]
    public async Task RunAsync_ReportsZygoteExitOutcomes()
    {
        await using var context = new LauncherTestContext();
        var launcher = context.CreateLauncher("exits-after-ready");
        Assert.Equal(KernelRunOutcome.ZygoteExitedNormally, (await launcher.RunAsync()).Outcome);

        var crashing = context.CreateLauncher("crash-after-ready");
        Assert.Equal(KernelRunOutcome.ZygoteExitedUnexpectedly, (await crashing.RunAsync()).Outcome);

        var exitingEarly = context.CreateLauncher("exit-before-ready");
        Assert.Equal(KernelRunOutcome.ZygoteExitedUnexpectedly, (await exitingEarly.RunAsync()).Outcome);
    }

    [Fact]
    public async Task RunAsync_ReportsZygoteLaunchFailureAndTimeout()
    {
        await using var context = new LauncherTestContext();
        var missing = context.CreateLauncherWithExecutable(Path.Combine(Path.GetTempPath(), "starcloud-missing-zygote-" + Guid.NewGuid().ToString("N")));
        Assert.Equal(KernelRunOutcome.ZygoteLaunchFailed, (await missing.RunAsync()).Outcome);

        var timeout = context.CreateLauncher("never-ready", TimeSpan.FromMilliseconds(300));
        Assert.Equal(KernelRunOutcome.ZygoteStartupTimedOut, (await timeout.RunAsync()).Outcome);

        var badHandshake = context.CreateLauncher("bad-handshake");
        Assert.Equal(KernelRunOutcome.ZygoteLaunchFailed, (await badHandshake.RunAsync()).Outcome);
    }

    private sealed class LauncherTestContext : IAsyncDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "starcloud-launcher-" + Guid.NewGuid().ToString("N"));

        public LauncherTestContext()
        {
            Directory.CreateDirectory(_root);
        }

        public KernelLauncher CreateLauncher(string helperMode, TimeSpan? startupTimeout = null) =>
            CreateLauncherCore(HelperExecutablePath(), HelperArguments(helperMode), startupTimeout);

        public KernelLauncher CreateLauncherWithExecutable(string executable, TimeSpan? startupTimeout = null) =>
            CreateLauncherCore(executable, Array.Empty<string>(), startupTimeout);

        private KernelLauncher CreateLauncherCore(
            string executable,
            IReadOnlyList<string> arguments,
            TimeSpan? startupTimeout)
        {
            var manifest = CreateManifest(version: "1.0.0");
            var signed = CreateSignedManifest(manifest);
            var handler = new StubHttpMessageHandler(request =>
                request.RequestUri!.AbsolutePath.EndsWith(".sig", StringComparison.Ordinal)
                    ? new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(signed.Signature) }
                    : new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(signed.Json) });
            var checker = new CheckUpdate(
                "https://updates.example.test/latest.json",
                "1.0.0",
                new HttpClient(handler),
                new UpdateVerifier(signed.PublicKeyHex),
                Platform);
            var fakeHandoff = new NeverCalledHandoff();
            var coordinator = new UpdateCoordinator(
                checker,
                new UpdatePolicy(),
                new UpdateGateStore(_root),
                new UpdateStager(
                    new UpdateDownloader(new HttpClient(handler)),
                    new UpdateVerifier(),
                    Path.Combine(_root, "staging")),
                fakeHandoff,
                "1.0.0");

            return new KernelLauncher(
                coordinator,
                new KernelRecovery(Path.Combine(_root, "updater-result.json")),
                new ZygoteProcessSupervisor(),
                new ZygoteStartOptions(executable, arguments, _root, startupTimeout ?? TimeSpan.FromSeconds(5)),
                new UpdateHandoffContext(_root, Path.Combine(_root, "backup"), null, Array.Empty<string>()));
        }

        public ValueTask DisposeAsync()
        {
            try
            {
                Directory.Delete(_root, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return ValueTask.CompletedTask;
        }
    }

    private sealed class NeverCalledHandoff : IUpdateHandoffLauncher
    {
        public Task<UpdateHandoffResult> StartAsync(
            StagedUpdate stagedUpdate,
            UpdateHandoffContext context,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Handoff should not be called on the allow path.");
    }
}
