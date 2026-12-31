using System.Diagnostics;
using System.Text;
using Xunit;

namespace Starcloud.KernelCore.Tests;

public sealed class KernelEntryProcessIntegrationTests
{
    [Theory]
    [InlineData("exits-after-ready", null, 0)]
    [InlineData("crash-after-ready", null, 32)]
    [InlineData(null, "missing", 30)]
    public async Task KernelEntry_PropagatesZygoteLifecycleExitCodes(
        string? helperMode,
        string? missingExecutable,
        int expectedExitCode)
    {
        using var context = new KernelEntryProcessContext();
        var result = await context.RunAsync(helperMode, missingExecutable);

        Assert.Equal(expectedExitCode, result.ExitCode);
    }

    [Fact]
    public async Task KernelEntry_BlocksZygoteWhenMandatoryUpdateIsPending()
    {
        using var context = new KernelEntryProcessContext();
        var dataRoot = context.CreateDataRoot("mandatory");
        var gateDirectory = Path.Combine(dataRoot, "update");
        Directory.CreateDirectory(gateDirectory);
        var gatePath = Path.Combine(gateDirectory, "pending-mandatory.json");

        await File.WriteAllTextAsync(gatePath, """
        {
          "Manifest": {
            "version": "9.9.9",
            "component": "Kernel",
            "severity": "Hotfix",
            "minimumAllowedVersion": "0.1.0",
            "downloadUrl": "https://updates.example.test/mandatory.zip",
            "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "size": 100,
            "notes": "pending mandatory update",
            "targetPlatform": "any"
          },
          "RecordedAt": "2026-01-01T00:00:00+00:00"
        }
        """);

        var result = await context.RunAsync("exits-after-ready", dataRoot: dataRoot);

        Assert.Equal(20, result.ExitCode);
        Assert.True(File.Exists(gatePath), "The mandatory-update gate must remain persisted.");
    }

    private sealed class KernelEntryProcessContext : IDisposable
    {
        private readonly string _root = Path.Combine(
            Path.GetTempPath(),
            "starcloud-kernel-entry-e2e-" + Guid.NewGuid().ToString("N"));

        private readonly string _kernelAssembly;
        private readonly string _helperAssembly;

        public KernelEntryProcessContext()
        {
            Directory.CreateDirectory(_root);
            var repositoryRoot = FindRepositoryRoot();
            var configuration = Directory.GetParent(
                AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.Name
                ?? throw new InvalidOperationException("Unable to determine test build configuration.");

            _kernelAssembly = Path.Combine(
                repositoryRoot,
                "src",
                "Starcloud.KernelEntry",
                "bin",
                configuration,
                "net10.0",
                "Starcloud.KernelEntry.dll");
            _helperAssembly = Path.Combine(
                AppContext.BaseDirectory,
                "Starcloud.KernelCore.Tests.Helper.dll");

            if (!File.Exists(_kernelAssembly))
            {
                throw new FileNotFoundException("KernelEntry must be built with the solution before process integration tests run.", _kernelAssembly);
            }

            if (!File.Exists(_helperAssembly))
            {
                throw new FileNotFoundException("The process helper assembly was not copied to the test output.", _helperAssembly);
            }
        }

        public string CreateDataRoot(string name)
        {
            var path = Path.Combine(_root, name);
            Directory.CreateDirectory(path);
            return path;
        }

        public async Task<ProcessResult> RunAsync(
            string? helperMode,
            string? missingExecutable = null,
            string? dataRoot = null)
        {
            dataRoot ??= CreateDataRoot(Guid.NewGuid().ToString("N"));
            var startInfo = new ProcessStartInfo
            {
                FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add(_kernelAssembly);
            startInfo.ArgumentList.Add("--data-root");
            startInfo.ArgumentList.Add(dataRoot);
            startInfo.ArgumentList.Add("--zygote");
            startInfo.ArgumentList.Add(missingExecutable is null
                ? _helperAssembly
                : Path.Combine(_root, "missing-zygote-" + Guid.NewGuid().ToString("N")));

            if (helperMode is not null)
            {
                startInfo.Environment["STARCLOUD_TEST_HELPER_MODE"] = helperMode;
            }

            // Keep update checks deterministic and offline on every operating system.
            startInfo.Environment["HTTP_PROXY"] = "http://127.0.0.1:1";
            startInfo.Environment["HTTPS_PROXY"] = "http://127.0.0.1:1";
            startInfo.Environment["http_proxy"] = "http://127.0.0.1:1";
            startInfo.Environment["https_proxy"] = "http://127.0.0.1:1";
            startInfo.Environment["NO_PROXY"] = "";
            startInfo.Environment["no_proxy"] = "";

            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                throw new InvalidOperationException("Failed to start KernelEntry process.");
            }

            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch (InvalidOperationException)
                {
                    // The process exited between the timeout and the kill request.
                }

                await process.WaitForExitAsync();
                var timedOutOutput = await CombineOutputAsync(stdout, stderr);
                throw new TimeoutException(
                    $"KernelEntry did not exit within 30 seconds. Output:{Environment.NewLine}{timedOutOutput}");
            }

            return new ProcessResult(process.ExitCode, await CombineOutputAsync(stdout, stderr));
        }

        private static async Task<string> CombineOutputAsync(Task<string> stdout, Task<string> stderr)
        {
            var output = await stdout;
            var error = await stderr;
            return new StringBuilder()
                .AppendLine(output)
                .AppendLine(error)
                .ToString();
        }

        private static string FindRepositoryRoot()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
                 directory is not null;
                 directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Starcloud-Minecraft-Launcher.slnx")))
                {
                    return directory.FullName;
                }
            }

            throw new DirectoryNotFoundException("Unable to locate Starcloud-Minecraft-Launcher.slnx from the test output directory.");
        }

        public void Dispose()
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

    private sealed record ProcessResult(int ExitCode, string Output);
}
