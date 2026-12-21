using Starcloud.Kernel;
using Starcloud.Kernel.KernelConsts;
using Starcloud.Kernel.KernelFeatures;
using Starcloud.Kernel.KernelFeatures.KernelUpdate;
using Starcloud.Kernel.Supervision;
using Xunit;

namespace Starcloud.Kernel.Tests;

public class KernelEntryTests
{
    [Fact]
    public async Task StartsSupervisor_WhenNoMajorUpdate()
    {
        var supervisor = new FakeSupervisor();
        var installer = new FakeInstaller();
        var entry = new KernelEntry(new FakeChecker(hasUpdate: false), installer, supervisor);
        var result = await entry.StartAsync();
        Assert.False(result.ExitForUpdate);
        Assert.Equal(1, supervisor.RunCount);
        Assert.Empty(installer.Staged);
    }

    [Fact]
    public async Task StagesUpdateAndExits_WhenMajorUpdateAvailable()
    {
        var supervisor = new FakeSupervisor();
        var installer = new FakeInstaller();
        var checker = new FakeChecker(hasUpdate: true);
        var entry = new KernelEntry(checker, installer, supervisor, () => KernelWebAddressConsts.UpdateType.LATEST_ALPHA);
        var result = await entry.StartAsync();
        Assert.True(result.ExitForUpdate);
        Assert.Equal(0, supervisor.RunCount);
        Assert.Single(installer.Staged);
        Assert.Equal(KernelWebAddressConsts.UpdateType.LATEST_ALPHA, checker.LastType);
    }

    [Fact]
    public async Task StartsSupervisor_WhenUpdateCheckFails()
    {
        var supervisor = new FakeSupervisor();
        var installer = new FakeInstaller();
        var entry = new KernelEntry(new ThrowingChecker(), installer, supervisor);
        var result = await entry.StartAsync();
        Assert.False(result.ExitForUpdate);
        Assert.Equal(1, supervisor.RunCount);
        Assert.Contains("更新检查失败", entry.LastLog);
    }

    private sealed class FakeChecker(bool hasUpdate) : IUpdateChecker
    {
        public KernelWebAddressConsts.UpdateType? LastType { get; private set; }
        public Task<UpdateCheckResult> CheckAsync(KernelWebAddressConsts.UpdateType type, CancellationToken cancellationToken = default)
        {
            LastType = type;
            var manifest = new UpdateManifest { Version = hasUpdate ? "2.0.0" : "1.0.0", Notes = "" };
            return Task.FromResult(new UpdateCheckResult(manifest, new Uri("https://starcloudfur.cn/downloads/latest.json"), false, "1.0.0", hasUpdate));
        }
    }

    private sealed class ThrowingChecker : IUpdateChecker
    {
        public Task<UpdateCheckResult> CheckAsync(KernelWebAddressConsts.UpdateType type, CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("offline");
    }

    private sealed class FakeInstaller : IKernelUpdateInstaller
    {
        public List<UpdateCheckResult> Staged { get; } = [];
        public Task<StagedUpdate> DownloadAndStageAsync(UpdateCheckResult update, CancellationToken cancellationToken = default)
        {
            Staged.Add(update);
            return Task.FromResult(new StagedUpdate(update.Manifest.Version, "staging", "file", "hash", 1));
        }
    }

    private sealed class FakeSupervisor : IKernelSupervisor
    {
        public int RunCount { get; private set; }
        public KernelState State => KernelState.Stopped;
        public event Action<KernelState>? StateChanged { add { } remove { } }
        public event Action<CrashDiagnostics>? CrashCollected { add { } remove { } }

        public Task<KernelRunResult> RunAsync(CancellationToken cancellationToken = default)
        {
            RunCount++;
            return Task.FromResult(new KernelRunResult(KernelState.Stopped, 1, 0, null));
        }

        public Task StopAsync() => Task.CompletedTask;
    }
}
