using System.Text.Json;
using ServiceZygote.Bootstrap;
using ServiceZygote.Communication;
using ServiceZygote.Diagnostics;
using ServiceZygote.Discovery;
using ServiceZygote.Lifecycle;
using ServiceZygote.Manifest;
using ServiceZygote.Registry;
using ServiceZygote.Resolution;
using ServiceZygote.Runtime;
using ServiceZygote.Update;
using Starcloud.Plugin.Abstractions.Communication;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Resolution;
using Starcloud.Plugin.Abstractions.Runtime;
using Starcloud.Plugin.Abstractions.Update;

namespace Starcloud.Zygote.Tests;

public sealed class StartupReportBuilderTests
{
    private static PluginDescriptor Descriptor(string id) => new(
        new PluginManifest { Id = id, Name = id, Version = "1.1.0", RuntimeType = PluginRuntimeType.DotNet, RuntimeEntry = id + ".dll" },
        "/plugins/" + id,
        "/plugins/" + id + "/" + id + ".dll");

    [Fact]
    public void Build_FormatsOrderBlockedAndWarnings()
    {
        var plan = new DependencyPlan(
            [Descriptor("core"), Descriptor("app")],
            [new ResolutionIssue("broken", "缺少依赖 x *", PluginState.DependencyMissing)],
            [new ResolutionIssue("app", "可选依赖 y * 未启用", PluginState.DependencyMissing)]);
        var report = new StartupReportBuilder().Build(plan);
        Assert.Contains("激活顺序（2）：", report);
        Assert.Contains("1. core 1.1.0 [DotNet]", report);
        Assert.Contains("2. app 1.1.0 [DotNet]", report);
        Assert.Contains("阻断：", report);
        Assert.Contains("  - broken: 缺少依赖 x *", report);
        Assert.Contains("提示：", report);
        Assert.Contains("  - app: 可选依赖 y * 未启用", report);
    }

    [Fact]
    public void Build_EmptyPlanHasExplicitMarkers()
    {
        var report = new StartupReportBuilder().Build(DependencyPlan.Empty);
        Assert.Contains("激活顺序（0）：", report);
        Assert.Contains("无", report);
    }
}

public sealed class UpdateCoordinatorTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "starcloud-zygote-update-tests", Guid.NewGuid().ToString("N"));

    public UpdateCoordinatorTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void CompareActualReportsMissingDisabledAndVersionMismatch()
    {
        var coordinator = new UpdateCoordinator();
        coordinator.SetDesired(new PluginDesiredState("a", Enabled: true, "1.0.0"));
        coordinator.SetDesired(new PluginDesiredState("b", Enabled: false));
        coordinator.SetDesired(new PluginDesiredState("c", Enabled: true, "2.0.0"));
        var changes = coordinator.CompareActual([
            new PluginActualState("a", "1.0.0", Running: true),
            new PluginActualState("b", "1.0.0", Running: true),
            new PluginActualState("c", "1.0.0", Running: false),
            new PluginActualState("d", "1.0.0", Running: true),
        ]);
        Assert.DoesNotContain(changes, c => c.PluginId == "a");
        Assert.Contains(changes, c => c.PluginId == "b" && c.Desired!.Enabled == false && c.Actual!.Running);
        Assert.Contains(changes, c => c.PluginId == "c" && c.Desired!.Version == "2.0.0" && c.Actual!.Version == "1.0.0");
        Assert.Contains(changes, c => c.PluginId == "d" && c.Desired is null);
    }

    [Fact]
    public void CommitPendingSwapsTargetAndRollbackRestores()
    {
        var target = Path.Combine(_root, "target");
        var staging = Path.Combine(_root, "staging");
        Directory.CreateDirectory(target);
        Directory.CreateDirectory(staging);
        File.WriteAllText(Path.Combine(target, "version.txt"), "old");
        File.WriteAllText(Path.Combine(staging, "version.txt"), "new");
        var coordinator = new UpdateCoordinator();

        var commit = coordinator.CommitPending("a", target, staging, previousVersion: "1.0.0");
        Assert.Equal("new", File.ReadAllText(Path.Combine(target, "version.txt")));
        Assert.False(Directory.Exists(staging));
        Assert.NotNull(commit.BackupDirectory);
        Assert.Equal("old", File.ReadAllText(Path.Combine(commit.BackupDirectory!, "version.txt")));

        coordinator.RollbackPending(commit);
        Assert.Equal("old", File.ReadAllText(Path.Combine(target, "version.txt")));
        Assert.False(Directory.Exists(commit.BackupDirectory!));
    }

    [Fact]
    public void CommitPendingIntoFreshTargetLeavesNoBackupAndRollbackRemovesTarget()
    {
        var target = Path.Combine(_root, "fresh-target");
        var staging = Path.Combine(_root, "fresh-staging");
        Directory.CreateDirectory(staging);
        File.WriteAllText(Path.Combine(staging, "version.txt"), "new");
        var coordinator = new UpdateCoordinator();
        var commit = coordinator.CommitPending("a", target, staging);
        Assert.Null(commit.BackupDirectory);
        Assert.Equal("new", File.ReadAllText(Path.Combine(target, "version.txt")));
        coordinator.RollbackPending(commit);
        Assert.False(Directory.Exists(target));
    }

    [Fact]
    public void CommitPendingRejectsMissingStaging()
    {
        var coordinator = new UpdateCoordinator();
        Assert.Throws<DirectoryNotFoundException>(() => coordinator.CommitPending("a", Path.Combine(_root, "t"), Path.Combine(_root, "missing")));
    }
}

public sealed class RuntimeInfrastructureTests
{
    [Fact]
    public async Task DotNetAdapterLoadsPluginTypeFromAssembly()
    {
        var descriptor = new PluginDescriptor(
            new PluginManifest { Id = "p", Name = "p", Version = "1.0.0", RuntimeType = PluginRuntimeType.DotNet, RuntimeEntry = typeof(RecordingPlugin).Assembly.Location },
            "/plugins/p",
            typeof(RecordingPlugin).Assembly.Location);
        var adapter = new DotNetRuntimeAdapter();
        await using var handle = await adapter.LoadAsync(descriptor);
        var context = new TestContext();
        await handle.InitializeAsync(context);
        await handle.StartAsync();
        await handle.StopAsync();
        Assert.NotNull(context);
    }

    [Fact]
    public async Task DotNetAdapterReportsMissingAssembly()
    {
        var descriptor = new PluginDescriptor(
            new PluginManifest { Id = "p", Name = "p", Version = "1.0.0", RuntimeType = PluginRuntimeType.DotNet, RuntimeEntry = "missing.dll" },
            "/plugins/p",
            Path.Combine(Path.GetTempPath(), "missing-plugin-" + Guid.NewGuid().ToString("N") + ".dll"));
        await Assert.ThrowsAsync<FileNotFoundException>(() => new DotNetRuntimeAdapter().LoadAsync(descriptor));
    }

    [Fact]
    public async Task StreamIpcChannelRoundTripsAcrossDuplexStream()
    {
        using var left = new MemoryDuplexStream();
        using var right = new MemoryDuplexStream();
        left.Connect(right);
        right.Connect(left);
        var codec = new JsonIpcMessageCodec(IpcLimits.Default);
        await using var client = new StreamIpcChannel(left, codec, ownsStream: false);
        await using var server = new StreamIpcChannel(right, codec, ownsStream: false);
        await client.SendAsync(new IpcMessage("ping", "1", "zygote", "ui", null, null));
        await using var enumerator = server.ReadAllAsync().GetAsyncEnumerator();
        Assert.True(await enumerator.MoveNextAsync());
        Assert.Equal("ping", enumerator.Current.Type);
    }

    [Fact]
    public async Task ProcessExternalRuntimeHostEchoesThroughCat()
    {
        if (!File.Exists("/bin/cat"))
        {
            return;
        }
        var codec = new JsonIpcMessageCodec(IpcLimits.Default);
        await using var host = new ProcessExternalRuntimeHost(
            PluginRuntimeType.JavaScript,
            new System.Diagnostics.ProcessStartInfo("/bin/cat") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false },
            codec);
        await host.StartAsync();
        Assert.True(host.IsRunning);
        await host.SendAsync(new IpcMessage("echo", "1", "zygote", null, "c1", JsonSerializer.SerializeToElement(new { n = 1 })));
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var enumerator = host.ReadAllAsync(cts.Token).GetAsyncEnumerator(cts.Token);
        Assert.True(await enumerator.MoveNextAsync());
        Assert.Equal("echo", enumerator.Current.Type);
        Assert.Equal("c1", enumerator.Current.CorrelationId);
        await host.StopAsync();
        Assert.False(host.IsRunning);
    }

    private sealed class TestContext : IPluginContext
    {
        public PluginManifest Manifest { get; } = new() { Id = "p", Name = "p", Version = "1.0.0", RuntimeType = PluginRuntimeType.DotNet, RuntimeEntry = "p.dll" };
        public IServiceRegistry Services => throw new NotSupportedException();
        public IEventBus Events => throw new NotSupportedException();
        public IPluginLogger Log => throw new NotSupportedException();
        public IPluginPaths Paths => throw new NotSupportedException();
        public IReadOnlyCollection<string> Permissions => [];
    }
}

public sealed class MemoryDuplexStream : Stream
{
    private readonly System.Threading.Channels.Channel<byte[]> _chunks = System.Threading.Channels.Channel.CreateUnbounded<byte[]>();
    private MemoryDuplexStream? _peer;
    private byte[] _current = [];
    private int _pos;

    public void Connect(MemoryDuplexStream peer) => _peer = peer;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count)
    {
        var copy = new byte[count];
        Array.Copy(buffer, offset, copy, 0, count);
        _peer!._chunks.Writer.TryWrite(copy);
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        _peer!._chunks.Writer.TryWrite(buffer.ToArray());
        await Task.CompletedTask;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_pos >= _current.Length)
        {
            if (!_chunks.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult() || !_chunks.Reader.TryRead(out _current!))
            {
                return 0;
            }
            _pos = 0;
        }
        var n = Math.Min(count, _current.Length - _pos);
        Array.Copy(_current, _pos, buffer, offset, n);
        _pos += n;
        return n;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_pos >= _current.Length)
        {
            if (!await _chunks.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                return 0;
            }
            if (!_chunks.Reader.TryRead(out _current!))
            {
                return 0;
            }
            _pos = 0;
        }
        var n = Math.Min(buffer.Length, _current.Length - _pos);
        _current.AsSpan(_pos, n).CopyTo(buffer.Span);
        _pos += n;
        return n;
    }
}
