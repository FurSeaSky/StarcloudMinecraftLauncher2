using System.IO.Compression;
using System.Net;
using Starcloud.KernelCore.Bootstrap;
using Starcloud.KernelCore.Bootstrap.enums;
using Starcloud.KernelCore.Update;
using Starcloud.KernelCore.Update.enums;
using Starcloud.Updater.Contracts;
using Starcloud.Zygote.Contracts;
using Starcloud.Zygote.Contracts.enums;
using Xunit;
using static Starcloud.KernelCore.Tests.UpdateManifestTestHelper;

namespace Starcloud.KernelCore.Tests;

public sealed class UpdatePolicyTests
{
    [Fact]
    public void Evaluate_AllowsLaunchWhenUpToDate()
    {
        var decision = new UpdatePolicy().Evaluate(
            new UpdateCheckResult(UpdateCheckStatus.UpToDate, null, null),
            null,
            new Version(1, 0, 0));

        Assert.Equal(UpdateGateAction.AllowLaunch, decision.Action);
    }

    [Fact]
    public void Evaluate_AllowsLaunchWithOptionalUpdate()
    {
        var decision = new UpdatePolicy().Evaluate(
            new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, CreateManifest(severity: UpdateSeverity.Optional), null),
            null,
            new Version(1, 0, 0));

        Assert.Equal(UpdateGateAction.AllowLaunchWithOptionalUpdate, decision.Action);
        Assert.False(decision.IsMandatory);
    }

    [Fact]
    public void Evaluate_LetsOrdinaryCheckFailureContinueButBlocksWhenConfigured()
    {
        var failed = new UpdateCheckResult(UpdateCheckStatus.Failed, null, "network");
        Assert.Equal(
            UpdateGateAction.AllowLaunch,
            new UpdatePolicy().Evaluate(failed, null, new Version(1, 0, 0)).Action);

        var strict = new UpdatePolicy(new UpdatePolicyOptions
        {
            CheckFailureBehavior = UpdateCheckFailureBehavior.BlockLaunch,
        });
        Assert.Equal(
            UpdateGateAction.BlockLaunch,
            strict.Evaluate(failed, null, new Version(1, 0, 0)).Action);
    }

    [Fact]
    public void Evaluate_DoesNotBypassPendingMandatoryUpdateWhenCheckFails()
    {
        var decision = new UpdatePolicy().Evaluate(
            new UpdateCheckResult(UpdateCheckStatus.Failed, null, "network"),
            new PendingMandatoryUpdate(CreateManifest(version: "2.0.0", severity: UpdateSeverity.Hotfix), DateTimeOffset.UtcNow),
            new Version(1, 0, 0));

        Assert.Equal(UpdateGateAction.InstallMandatoryUpdate, decision.Action);
        Assert.True(decision.IsMandatory);
    }

    [Fact]
    public void Evaluate_ClearsPendingMandatoryUpdateOnceInstalledVersionIsRunning()
    {
        var decision = new UpdatePolicy().Evaluate(
            new UpdateCheckResult(UpdateCheckStatus.UpToDate, null, null),
            new PendingMandatoryUpdate(CreateManifest(version: "2.0.0", severity: UpdateSeverity.Hotfix), DateTimeOffset.UtcNow),
            new Version(2, 0, 0));

        Assert.Equal(UpdateGateAction.AllowLaunch, decision.Action);
        Assert.True(decision.ClearPendingMandatory);
    }
}

public sealed class UpdateArtifactAndStagerTests
{
    [Fact]
    public void VerifyArtifact_RejectsHashMismatch()
    {
        var path = Path.Combine(Path.GetTempPath(), "starcloud-update-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(path, "hello");
        try
        {
            var verifier = new UpdateVerifier();
            var wrongHash = CreateManifest(sha256: new string('0', 64), size: 5);
            Assert.Throws<InvalidDataException>(() => verifier.VerifyArtifact(path, wrongHash));

            var wrongSize = CreateManifest(sha256: Sha256Hex(File.ReadAllBytes(path)), size: 4);
            Assert.Throws<InvalidDataException>(() => verifier.VerifyArtifact(path, wrongSize));

            var valid = CreateManifest(sha256: Sha256Hex(File.ReadAllBytes(path)), size: 5);
            verifier.VerifyArtifact(path, valid);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Stager_DownloadsVerifiesAndExtractsZip()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-stage-" + Guid.NewGuid().ToString("N"));
        var payload = CreateZipBytes(("Starcloud.Zygote.dll", "dummy"));
        var manifest = CreateManifest(
            version: "2.0.0",
            downloadUrl: "https://updates.example.test/kernel-2.0.0.zip",
            sha256: Sha256Hex(payload),
            size: payload.Length);
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload),
        });
        try
        {
            var stager = new UpdateStager(
                new UpdateDownloader(new HttpClient(handler)),
                new UpdateVerifier(),
                Path.Combine(root, "staging"));
            var staged = await stager.StageAsync(manifest);

            Assert.Equal("2.0.0", staged.Version);
            Assert.True(File.Exists(Path.Combine(staged.StagingDirectory, "Starcloud.Zygote.dll")));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Stager_RejectsHashMismatch()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-stage-" + Guid.NewGuid().ToString("N"));
        var payload = CreateZipBytes(("a.txt", "x"));
        var manifest = CreateManifest(
            downloadUrl: "https://updates.example.test/kernel.zip",
            sha256: new string('a', 64),
            size: payload.Length);
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload),
        });
        try
        {
            var stager = new UpdateStager(
                new UpdateDownloader(new HttpClient(handler)),
                new UpdateVerifier(),
                Path.Combine(root, "staging"));
            await Assert.ThrowsAsync<InvalidDataException>(() => stager.StageAsync(manifest));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Stager_RejectsTraversalEntry()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-stage-" + Guid.NewGuid().ToString("N"));
        var payload = CreateZipBytes(("../escape.txt", "x"));
        var manifest = CreateManifest(
            downloadUrl: "https://updates.example.test/kernel.zip",
            sha256: Sha256Hex(payload),
            size: payload.Length);
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload),
        });
        try
        {
            var stager = new UpdateStager(
                new UpdateDownloader(new HttpClient(handler)),
                new UpdateVerifier(),
                Path.Combine(root, "staging"));
            await Assert.ThrowsAsync<InvalidDataException>(() => stager.StageAsync(manifest));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}

public sealed class UpdateCoordinatorAndLauncherGateTests
{
    [Fact]
    public async Task Coordinator_HandsMandatoryUpdateToUpdaterWithoutLaunchingZygote()
    {
        var context = await CreateContextAsync(
            UpdateCheckStatus.MandatoryUpdate,
            CreateManifest(version: "2.0.0", severity: UpdateSeverity.Hotfix, downloadUrl: "https://updates.example.test/kernel.zip"),
            new[] { ("a.txt", "new") });
        try
        {
            var handoff = new FakeHandoffLauncher();
            var coordinator = context.CreateCoordinator(handoff);
            var result = await coordinator.RunAsync(context.HandoffContext);

            Assert.Equal(UpdateCoordinatorOutcome.HandOffToUpdater, result.Outcome);
            Assert.True(handoff.Called);
            Assert.NotNull(context.GateStore.Read());
        }
        finally
        {
            context.Dispose();
        }
    }

    [Fact]
    public async Task Coordinator_BlocksLaunchWhenMandatoryInstallFails()
    {
        var context = await CreateContextAsync(
            UpdateCheckStatus.MandatoryUpdate,
            CreateManifest(version: "2.0.0", severity: UpdateSeverity.Required, downloadUrl: "https://updates.example.test/kernel.zip"),
            new[] { ("a.txt", "new") },
            corruptDownload: true);
        try
        {
            var handoff = new FakeHandoffLauncher();
            var coordinator = context.CreateCoordinator(handoff);
            var result = await coordinator.RunAsync(context.HandoffContext);

            Assert.Equal(UpdateCoordinatorOutcome.Blocked, result.Outcome);
            Assert.False(handoff.Called);
            Assert.NotNull(context.GateStore.Read());
        }
        finally
        {
            context.Dispose();
        }
    }

    [Fact]
    public async Task Coordinator_BlocksLaunchWhenUpdaterCannotStart()
    {
        var context = await CreateContextAsync(
            UpdateCheckStatus.MandatoryUpdate,
            CreateManifest(version: "2.0.0", severity: UpdateSeverity.Hotfix, downloadUrl: "https://updates.example.test/kernel.zip"),
            new[] { ("a.txt", "new") });
        try
        {
            var handoff = new FakeHandoffLauncher { Result = new UpdateHandoffResult(false, "missing updater") };
            var coordinator = context.CreateCoordinator(handoff);
            var result = await coordinator.RunAsync(context.HandoffContext);

            Assert.Equal(UpdateCoordinatorOutcome.Blocked, result.Outcome);
        }
        finally
        {
            context.Dispose();
        }
    }

    [Fact]
    public async Task Coordinator_AttemptsPendingMandatoryUpdateEvenWhenCheckFails()
    {
        var context = await CreateContextAsync(
            UpdateCheckStatus.Failed,
            manifest: null,
            payload: null);
        try
        {
            context.GateStore.Write(new PendingMandatoryUpdate(
                CreateManifest(
                    version: "2.0.0",
                    severity: UpdateSeverity.Hotfix,
                    downloadUrl: "https://updates.example.test/kernel.zip",
                    sha256: Sha256Hex(CreateZipBytes(("a.txt", "new"))),
                    size: CreateZipBytes(("a.txt", "new")).Length),
                DateTimeOffset.UtcNow));
            var handoff = new FakeHandoffLauncher();
            var coordinator = context.CreateCoordinator(handoff, payload: new[] { ("a.txt", "new") });
            var result = await coordinator.RunAsync(context.HandoffContext);

            Assert.Equal(UpdateCoordinatorOutcome.HandOffToUpdater, result.Outcome);
        }
        finally
        {
            context.Dispose();
        }
    }

    [Fact]
    public async Task Launcher_LaunchesZygoteOnNormalAllowPath()
    {
        var context = await CreateContextAsync(UpdateCheckStatus.UpToDate, null, null);
        try
        {
            var launcher = context.CreateLauncher(new FakeHandoffLauncher());
            var result = await launcher.RunAsync(new CancellationTokenSource(TimeSpan.FromSeconds(2)).Token);

            Assert.Equal(KernelRunOutcome.Cancelled, result.Outcome);
        }
        finally
        {
            context.Dispose();
        }
    }

    [Fact]
    public async Task Launcher_DoesNotLaunchZygoteWhenMandatoryUpdateBlocked()
    {
        var context = await CreateContextAsync(
            UpdateCheckStatus.MandatoryUpdate,
            CreateManifest(version: "2.0.0", severity: UpdateSeverity.Hotfix, downloadUrl: "https://updates.example.test/kernel.zip"),
            payload: null);
        try
        {
            var launcher = context.CreateLauncher(new FakeHandoffLauncher());
            var result = await launcher.RunAsync();

            Assert.Equal(KernelRunOutcome.BlockedByUpdateGate, result.Outcome);
        }
        finally
        {
            context.Dispose();
        }
    }

    [Fact]
    public async Task Launcher_DoesNotLaunchZygoteBeforePendingMandatoryUpdateInstalled()
    {
        var context = await CreateContextAsync(UpdateCheckStatus.Failed, null, null);
        try
        {
            context.GateStore.Write(new PendingMandatoryUpdate(CreateManifest(version: "2.0.0"), DateTimeOffset.UtcNow));
            var launcher = context.CreateLauncher(new FakeHandoffLauncher { Result = new UpdateHandoffResult(false, "no updater") });
            var result = await launcher.RunAsync();

            Assert.Equal(KernelRunOutcome.BlockedByUpdateGate, result.Outcome);
        }
        finally
        {
            context.Dispose();
        }
    }

    private static async Task<GateTestContext> CreateContextAsync(
        UpdateCheckStatus status,
        UpdateManifest? manifest,
        (string Path, string Content)[]? payload,
        bool corruptDownload = false)
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-gate-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var dataRoot = Path.Combine(root, "data");
        var installRoot = Path.Combine(root, "install");
        Directory.CreateDirectory(dataRoot);
        Directory.CreateDirectory(installRoot);

        var gateStore = new UpdateGateStore(dataRoot);
        var manifestForCheck = manifest;
        byte[]? payloadBytes = null;
        if (manifest is not null)
        {
            payloadBytes = payload is null ? new byte[] { 1, 2, 3 } : CreateZipBytes(payload);
            var realHash = corruptDownload ? new string('b', 64) : Sha256Hex(payloadBytes);
            manifestForCheck = manifest with { Sha256 = realHash, Size = payloadBytes.Length };
        }

        CheckUpdate checker;
        if (status == UpdateCheckStatus.Failed && manifestForCheck is null)
        {
            var failingHandler = new StubHttpMessageHandler(_ => throw new HttpRequestException("network down"));
            checker = new CheckUpdate(
                "https://updates.example.test/latest.json",
                "1.0.0",
                new HttpClient(failingHandler),
                new UpdateVerifier(),
                Platform);
        }
        else if (status == UpdateCheckStatus.UpToDate)
        {
            checker = CreateUpToDateChecker();
        }
        else
        {
            Assert.NotNull(manifestForCheck);
            var signed = CreateSignedManifest(manifestForCheck!);
            var handler = new StubHttpMessageHandler(request =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path.EndsWith(".sig", StringComparison.Ordinal))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(signed.Signature) };
                }

                if (path.EndsWith(".json", StringComparison.Ordinal))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(signed.Json) };
                }

                if (status == UpdateCheckStatus.Failed)
                {
                    throw new HttpRequestException("download failed");
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(payloadBytes ?? new byte[] { 1, 2, 3 }),
                };
            });
            checker = new CheckUpdate(
                "https://updates.example.test/latest.json",
                "1.0.0",
                new HttpClient(handler),
                new UpdateVerifier(signed.PublicKeyHex),
                Platform);
        }

        return new GateTestContext(root, dataRoot, installRoot, checker, gateStore,
            new UpdateHandoffContext(installRoot, Path.Combine(dataRoot, "backup"), null, Array.Empty<string>()),
            payloadBytes ?? new byte[] { 1, 2, 3 });
    }

    private static CheckUpdate CreateUpToDateChecker()
    {
        var manifest = CreateManifest(version: "1.0.0");
        var signed = CreateSignedManifest(manifest);
        var handler = new StubHttpMessageHandler(request =>
            request.RequestUri!.AbsolutePath.EndsWith(".sig", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(signed.Signature) }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(signed.Json) });
        return new CheckUpdate(
            "https://updates.example.test/latest.json",
            "1.0.0",
            new HttpClient(handler),
            new UpdateVerifier(signed.PublicKeyHex),
            Platform);
    }

    private sealed class FakeHandoffLauncher : IUpdateHandoffLauncher
    {
        public bool Called { get; private set; }

        public UpdateHandoffResult Result { get; set; } = new(true, null);

        public Task<UpdateHandoffResult> StartAsync(
            StagedUpdate stagedUpdate,
            UpdateHandoffContext context,
            CancellationToken cancellationToken = default)
        {
            Called = true;
            return Task.FromResult(Result);
        }
    }

    private sealed class GateTestContext : IDisposable
    {
        private readonly string _root;
        private readonly CheckUpdate _checker;
        private readonly byte[] _defaultPayload;

        public GateTestContext(
            string root,
            string dataRoot,
            string installRoot,
            CheckUpdate checker,
            UpdateGateStore gateStore,
            UpdateHandoffContext handoffContext,
            byte[] defaultPayload)
        {
            _root = root;
            _checker = checker;
            _defaultPayload = defaultPayload;
            GateStore = gateStore;
            HandoffContext = handoffContext;
            DataRoot = dataRoot;
            InstallRoot = installRoot;
        }

        public string DataRoot { get; }
        public string InstallRoot { get; }
        public UpdateGateStore GateStore { get; }
        public UpdateHandoffContext HandoffContext { get; }

        public UpdateCoordinator CreateCoordinator(
            IUpdateHandoffLauncher handoff,
            (string Path, string Content)[]? payload = null)
        {
            var bytes = payload is null ? _defaultPayload : CreateZipBytes(payload);
            var manifest = CreateManifest(
                version: "2.0.0",
                downloadUrl: "https://updates.example.test/kernel.zip",
                sha256: Sha256Hex(bytes),
                size: bytes.Length);
            var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(bytes),
            });
            var stager = new UpdateStager(
                new UpdateDownloader(new HttpClient(handler)),
                new UpdateVerifier(),
                Path.Combine(DataRoot, "update", "staging"));
            // Reuse checker but for pending-mandatory test allow Stager to download manifest URL.
            return new UpdateCoordinator(
                _checker,
                new UpdatePolicy(),
                GateStore,
                stager,
                handoff,
                "1.0.0");
        }

        public KernelLauncher CreateLauncher(IUpdateHandoffLauncher handoff)
        {
            var helperPath = Path.Combine(AppContext.BaseDirectory, "Starcloud.KernelCore.Tests.Helper");
            if (!File.Exists(helperPath))
            {
                helperPath += ".exe";
            }

            var coordinator = CreateCoordinator(handoff);
            return new KernelLauncher(
                coordinator,
                new KernelRecovery(Path.Combine(DataRoot, "update", "updater-result.json")),
                new ZygoteProcessSupervisor(),
                new ZygoteStartOptions(helperPath, new[] { "ready" }, InstallRoot, TimeSpan.FromSeconds(5)),
                HandoffContext);
        }

        public void Dispose()
        {
            if (Directory.Exists(_root))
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
            }
        }
    }
}
