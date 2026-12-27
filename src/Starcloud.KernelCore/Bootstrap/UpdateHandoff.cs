using System.ComponentModel;
using System.Diagnostics;
using Starcloud.Updater.Contracts;
using Starcloud.Updater.Contracts.dto;

namespace Starcloud.KernelCore.Bootstrap;

public sealed record UpdateHandoffContext(
    string TargetDirectory,
    string BackupDirectory,
    string? RestartExecutablePath,
    IReadOnlyList<string> RestartArguments);

public sealed record UpdateHandoffResult(bool Started, string? Error);

public interface IUpdateHandoffLauncher
{
    Task<UpdateHandoffResult> StartAsync(
        StagedUpdate stagedUpdate,
        UpdateHandoffContext context,
        CancellationToken cancellationToken = default);
}

public sealed class UpdateHandoffLauncher : IUpdateHandoffLauncher
{
    private readonly string _updaterExecutablePath;
    private readonly string _resultFilePath;
    private readonly Action<string>? _log;

    public UpdateHandoffLauncher(
        string updaterExecutablePath,
        string resultFilePath,
        Action<string>? log = null)
    {
        if (string.IsNullOrWhiteSpace(updaterExecutablePath))
        {
            throw new ArgumentException("Updater executable path is required.", nameof(updaterExecutablePath));
        }

        if (string.IsNullOrWhiteSpace(resultFilePath))
        {
            throw new ArgumentException("Updater result file path is required.", nameof(resultFilePath));
        }

        _updaterExecutablePath = Path.GetFullPath(updaterExecutablePath);
        _resultFilePath = Path.GetFullPath(resultFilePath);
        _log = log;
    }

    public Task<UpdateHandoffResult> StartAsync(
        StagedUpdate stagedUpdate,
        UpdateHandoffContext context,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_updaterExecutablePath))
        {
            return Task.FromResult(new UpdateHandoffResult(
                false,
                $"Updater executable not found: {_updaterExecutablePath}"));
        }

        if (File.Exists(_resultFilePath))
        {
            File.Delete(_resultFilePath);
        }

        var request = new UpdaterRequest(
            stagedUpdate.StagingDirectory,
            context.TargetDirectory,
            context.BackupDirectory,
            _resultFilePath,
            context.RestartExecutablePath,
            context.RestartArguments,
            Environment.ProcessId);

        var arguments = UpdaterProtocol.BuildArguments(request);
        var startInfo = new ProcessStartInfo
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_updaterExecutablePath) ?? AppContext.BaseDirectory,
        };

        if (string.Equals(Path.GetExtension(_updaterExecutablePath), ".dll", StringComparison.OrdinalIgnoreCase))
        {
            startInfo.FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
            startInfo.ArgumentList.Add(_updaterExecutablePath);
        }
        else
        {
            startInfo.FileName = _updaterExecutablePath;
        }

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            var process = Process.Start(startInfo);
            if (process is null)
            {
                return Task.FromResult(new UpdateHandoffResult(false, "Failed to start updater process."));
            }

            process.Dispose();
            _log?.Invoke($"已启动独立更新器：{startInfo.FileName}");
            return Task.FromResult(new UpdateHandoffResult(true, null));
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return Task.FromResult(new UpdateHandoffResult(false, ex.Message));
        }
    }
}
