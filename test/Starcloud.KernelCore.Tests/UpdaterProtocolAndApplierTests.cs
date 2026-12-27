using System.Diagnostics;
using Starcloud.Updater;
using Starcloud.Updater.Contracts;
using Starcloud.Updater.Contracts.dto;
using Xunit;
using static Starcloud.KernelCore.Tests.UpdateManifestTestHelper;

namespace Starcloud.KernelCore.Tests;

public sealed class UpdaterProtocolTests
{
    [Fact]
    public void BuildArguments_RoundTripsThroughTryParse()
    {
        var request = new UpdaterRequest(
            "/tmp/staged",
            "/tmp/target",
            "/tmp/backup",
            "/tmp/result.json",
            "/tmp/KernelEntry",
            new[] { "--data-root", "/tmp/data", "--channel", "beta" },
            1234);

        var arguments = UpdaterProtocol.BuildArguments(request);

        Assert.True(UpdaterProtocol.TryParse(arguments, out var parsed, out var error), error);
        Assert.NotNull(parsed);
        Assert.Equal(request.StagedDirectory, parsed!.StagedDirectory);
        Assert.Equal(request.TargetDirectory, parsed.TargetDirectory);
        Assert.Equal(request.BackupDirectory, parsed.BackupDirectory);
        Assert.Equal(request.ResultFilePath, parsed.ResultFilePath);
        Assert.Equal(request.RestartExecutablePath, parsed.RestartExecutablePath);
        Assert.Equal(request.RestartArguments, parsed.RestartArguments);
        Assert.Equal(request.WaitProcessId, parsed.WaitProcessId);
    }

    [Fact]
    public void TryParse_RejectsMissingRequiredAndUnknownOptions()
    {
        Assert.False(UpdaterProtocol.TryParse(new[] { "--staged", "/tmp/s" }, out _, out _));
        Assert.False(UpdaterProtocol.TryParse(new[] { "--staged" }, out _, out _));
        Assert.False(UpdaterProtocol.TryParse(new[] { "--unknown", "x" }, out _, out _));
        Assert.False(UpdaterProtocol.TryParse(new[]
        {
            "--staged", "/tmp/s", "--target", "/tmp/t", "--backup", "/tmp/b", "--result", "/tmp/r",
            "--wait-pid", "0",
        }, out _, out _));
    }

    [Fact]
    public void UpdaterResultFile_RoundTripsAndReturnsNullForCorruptFile()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-result-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "result.json");
            Assert.Null(UpdaterResultFile.Read(path));

            var result = new UpdaterResult(true, null, true, null);
            UpdaterResultFile.Write(path, result);
            var read = UpdaterResultFile.Read(path);
            Assert.Equal(result, read);

            File.WriteAllText(path, "{not json");
            Assert.Null(UpdaterResultFile.Read(path));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}

public sealed class UpdateApplierTests
{
    [Fact]
    public void Apply_ReplacesExistingFileBacksItUpAndAddsNewFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-apply-" + Guid.NewGuid().ToString("N"));
        var staged = Path.Combine(root, "staged");
        var target = Path.Combine(root, "target");
        var backup = Path.Combine(root, "backup");
        Directory.CreateDirectory(staged);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(staged, "app.dll"), "new");
        File.WriteAllText(Path.Combine(staged, "added.txt"), "added");
        File.WriteAllText(Path.Combine(target, "app.dll"), "old");
        File.WriteAllText(Path.Combine(target, "keep.txt"), "keep");
        try
        {
            UpdateApplier.Apply(staged, target, backup);

            Assert.Equal("new", File.ReadAllText(Path.Combine(target, "app.dll")));
            Assert.Equal("added", File.ReadAllText(Path.Combine(target, "added.txt")));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(target, "keep.txt")));
            Assert.Equal("old", File.ReadAllText(Path.Combine(backup, "app.dll")));
            Assert.False(File.Exists(Path.Combine(backup, "keep.txt")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Apply_RollsBackAppliedFilesWhenCopyFails()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-rollback-" + Guid.NewGuid().ToString("N"));
        var staged = Path.Combine(root, "staged");
        var target = Path.Combine(root, "target");
        var backup = Path.Combine(root, "backup");
        Directory.CreateDirectory(staged);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(staged, "a.txt"), "new-a");
        File.WriteAllText(Path.Combine(staged, "b.txt"), "new-b");
        File.WriteAllText(Path.Combine(target, "a.txt"), "old-a");
        // 目标路径被目录占用，使 b.txt 复制失败，触发对 a.txt 的回滚。
        Directory.CreateDirectory(Path.Combine(target, "b.txt"));
        try
        {
            var exception = Record.Exception(() => UpdateApplier.Apply(staged, target, backup));
            Assert.True(exception is IOException or UnauthorizedAccessException, exception?.ToString());

            Assert.Equal("old-a", File.ReadAllText(Path.Combine(target, "a.txt")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task UpdaterProcess_AppliesStagedFilesAndWritesResult()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-updater-" + Guid.NewGuid().ToString("N"));
        var staged = Path.Combine(root, "staged");
        var target = Path.Combine(root, "target");
        var backup = Path.Combine(root, "backup");
        var resultPath = Path.Combine(root, "result.json");
        Directory.CreateDirectory(staged);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(staged, "app.dll"), "new");
        File.WriteAllText(Path.Combine(target, "app.dll"), "old");
        try
        {
            var request = new UpdaterRequest(staged, target, backup, resultPath, null, Array.Empty<string>(), null);
            var startInfo = new ProcessStartInfo
            {
                FileName = UpdaterExecutablePath(),
                UseShellExecute = false,
                RedirectStandardError = true,
            };
            foreach (var argument in UpdaterProtocol.BuildArguments(request))
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo)!;
            var stderr = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            Assert.True(process.ExitCode == UpdaterProtocol.ExitSuccess, stderr);
            Assert.Equal("new", File.ReadAllText(Path.Combine(target, "app.dll")));
            Assert.Equal("old", File.ReadAllText(Path.Combine(backup, "app.dll")));
            var result = UpdaterResultFile.Read(resultPath);
            Assert.NotNull(result);
            Assert.True(result!.Applied);
            Assert.Null(result.Error);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
