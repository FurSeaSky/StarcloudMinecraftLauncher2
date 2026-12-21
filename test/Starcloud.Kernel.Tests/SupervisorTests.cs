using Starcloud.Kernel.Supervision;
using Xunit;

namespace Starcloud.Kernel.Tests;

public class SupervisorTests
{
    private static SupervisorOptions CreateOptions(
        Func<IKernelProcessFactory, IKernelProcessFactory>? wrap = null,
        int maxCrashes = 3,
        TimeSpan? stableRun = null) => new()
    {
        ZygoteStartInfo = new KernelProcessStartInfo("zygote", []),
        MaxConsecutiveCrashes = maxCrashes,
        InitialRestartDelay = TimeSpan.Zero,
        MaxRestartDelay = TimeSpan.Zero,
        StableRunDuration = stableRun ?? TimeSpan.FromMinutes(1),
        DiagnosticsDirectory = "diag",
        Delay = (_, _) => Task.CompletedTask,
    };

    [Fact]
    public async Task RestartsUntilStable_RunStopsCleanly()
    {
        var factory = new ScriptedProcessFactory();
        factory.Enqueue(ProcessExit.Exit(1, TimeSpan.Zero));
        factory.Enqueue(ProcessExit.Exit(0, TimeSpan.Zero));
        factory.Enqueue(ProcessExit.Hang());
        var options = CreateOptions();
        var collector = new RecordingCollector();
        var supervisor = new KernelSupervisor(factory, collector, options);

        using var cts = new CancellationTokenSource();
        var runTask = supervisor.RunAsync(cts.Token);
        // 3rd process hangs; wait until starts == 3 then stop
        await WaitUntil(() => factory.CreatedCount == 3);
        await supervisor.StopAsync();
        var result = await runTask;
        Assert.Equal(KernelState.Stopped, result.FinalState);
        Assert.Equal(2, result.CrashCount);
        Assert.Equal(3, result.StartCount);
        Assert.Equal(2, collector.Reports.Count);
    }

    [Fact]
    public async Task GivesUp_AfterMaxConsecutiveCrashes()
    {
        var factory = new ScriptedProcessFactory();
        for (var i = 0; i < 5; i++)
        {
            factory.Enqueue(ProcessExit.Exit(2, TimeSpan.Zero));
        }
        var supervisor = new KernelSupervisor(factory, new RecordingCollector(), CreateOptions(maxCrashes: 3));
        var result = await supervisor.RunAsync();
        Assert.Equal(KernelState.Faulted, result.FinalState);
        Assert.Equal(3, result.StartCount);
        Assert.Equal(3, result.CrashCount);
        Assert.NotNull(result.LastCrash);
    }

    [Fact]
    public async Task StableRun_ResetsConsecutiveCrashCounter()
    {
        var factory = new ScriptedProcessFactory();
        factory.Enqueue(ProcessExit.Exit(1, TimeSpan.Zero));
        factory.Enqueue(ProcessExit.Exit(1, TimeSpan.FromSeconds(10)));
        factory.Enqueue(ProcessExit.Exit(1, TimeSpan.Zero));
        factory.Enqueue(ProcessExit.Exit(1, TimeSpan.Zero));
        var options = CreateOptions(maxCrashes: 2, stableRun: TimeSpan.FromSeconds(5));
        var supervisor = new KernelSupervisor(factory, new RecordingCollector(), options);
        var result = await supervisor.RunAsync();
        Assert.Equal(KernelState.Faulted, result.FinalState);
        Assert.Equal(4, result.CrashCount);
        Assert.Equal(4, result.StartCount);
    }

    [Fact]
    public void RestartPolicy_BacksOffAndExhausts()
    {
        var options = new SupervisorOptions
        {
            ZygoteStartInfo = new KernelProcessStartInfo("zygote", []),
            MaxConsecutiveCrashes = 4,
            InitialRestartDelay = TimeSpan.FromSeconds(1),
            MaxRestartDelay = TimeSpan.FromSeconds(3),
            BackoffMultiplier = 2,
        };

        var first = RestartPolicy.Decide(options, 1, TimeSpan.Zero);
        Assert.True(first.ShouldRestart);
        Assert.Equal(TimeSpan.FromSeconds(1), first.Delay);

        var second = RestartPolicy.Decide(options, 2, TimeSpan.Zero);
        Assert.Equal(TimeSpan.FromSeconds(2), second.Delay);

        var third = RestartPolicy.Decide(options, 3, TimeSpan.Zero);
        Assert.Equal(TimeSpan.FromSeconds(3), third.Delay);

        var exhausted = RestartPolicy.Decide(options, 4, TimeSpan.Zero);
        Assert.False(exhausted.ShouldRestart);
        Assert.True(exhausted.Exhausted);
    }

    [Fact]
    public async Task Stop_CancelsRestartDelay_ReturnsStopped()
    {
        var factory = new ScriptedProcessFactory();
        factory.Enqueue(ProcessExit.Exit(1, TimeSpan.Zero));
        factory.Enqueue(ProcessExit.Hang());
        var options = new SupervisorOptions
        {
            ZygoteStartInfo = new KernelProcessStartInfo("zygote", []),
            MaxConsecutiveCrashes = 5,
            InitialRestartDelay = TimeSpan.FromHours(1),
            MaxRestartDelay = TimeSpan.FromHours(1),
            DiagnosticsDirectory = "diag",
        };
        var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        options = options with
        {
            Delay = async (_, ct) =>
            {
                delayEntered.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            },
        };
        var supervisor = new KernelSupervisor(factory, new RecordingCollector(), options);
        var runTask = supervisor.RunAsync();
        await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(KernelState.Restarting, supervisor.State);
        await supervisor.StopAsync();
        var result = await runTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(KernelState.Stopped, result.FinalState);
        Assert.Equal(1, result.StartCount);
    }

    [Fact]
    public async Task FileCollector_CopiesDumpFilesAndWritesReport()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-kernel-collector-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source");
        var dest = Path.Combine(root, "diag");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "zygote.log"), "log");
        File.WriteAllText(Path.Combine(source, "core.1234"), "dump");
        try
        {
            var collector = new FileCrashDiagnosticsCollector(new[] { "*.log", "core.*" }, dest, source);
            var report = await collector.CollectAsync(new ZygoteExitInfo(1234, 139, DateTimeOffset.UtcNow, TimeSpan.FromSeconds(2)));
            Assert.Equal(1234, report.ProcessId);
            Assert.Equal(139, report.ExitCode);
            Assert.Equal(2, report.CollectedFiles.Count);
            Assert.All(report.CollectedFiles, f => Assert.True(File.Exists(f)));
            Assert.True(File.Exists(Path.Combine(report.OutputDirectory, "crash.json")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("condition not reached");
            }
            await Task.Delay(5);
        }
    }

    private static class ProcessExit
    {
        public static ProcessStep Exit(int exitCode, TimeSpan uptime) => new(exitCode, uptime, false);
        public static ProcessStep Hang() => new(0, TimeSpan.Zero, true);
    }

    private sealed record ProcessStep(int ExitCode, TimeSpan Uptime, bool Hang);

    private sealed class ScriptedProcessFactory : IKernelProcessFactory
    {
        private readonly Queue<ProcessStep> _steps = new();
        public int CreatedCount { get; private set; }
        public void Enqueue(ProcessStep step) => _steps.Enqueue(step);

        public IKernelProcess Create(KernelProcessStartInfo startInfo)
        {
            CreatedCount++;
            var step = _steps.Count > 0 ? _steps.Dequeue() : ProcessExit.Hang();
            return new ScriptedProcess(step);
        }
    }

    private sealed class ScriptedProcess(ProcessStep step) : IKernelProcess
    {
        private readonly TaskCompletionSource _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _started;
        private bool _killed;

        public int Id => 42;
        public bool HasExited { get; private set; }
        public int ExitCode { get; private set; }

        public void Start()
        {
            _started = true;
            if (!step.Hang)
            {
                HasExited = true;
                ExitCode = step.ExitCode;
                Uptime = step.Uptime;
                _exit.TrySetResult();
            }
        }

        public TimeSpan Uptime { get; private set; }

        public async Task WaitForExitAsync(CancellationToken ct = default)
        {
            using var reg = ct.Register(() =>
            {
                if (step.Hang)
                {
                    HasExited = true;
                    ExitCode = -1;
                    _exit.TrySetResult();
                }
            });
            await _exit.Task;
        }

        public bool TryKill()
        {
            if (_killed || !step.Hang)
            {
                return false;
            }
            _killed = true;
            HasExited = true;
            ExitCode = -1;
            _exit.TrySetResult();
            return true;
        }

        public void Dispose() { }
        public bool WasStarted => _started;
    }

    private sealed class RecordingCollector : ICrashDiagnosticsCollector
    {
        public List<CrashDiagnostics> Reports { get; } = [];
        public Task<CrashDiagnostics> CollectAsync(ZygoteExitInfo exitInfo, CancellationToken cancellationToken = default)
        {
            var report = new CrashDiagnostics(exitInfo.ProcessId, exitInfo.ExitCode, DateTimeOffset.UtcNow, "diag", []);
            Reports.Add(report);
            return Task.FromResult(report);
        }
    }
}
