using System.Diagnostics;
using Starcloud.Updater.Contracts;
using Starcloud.Updater.Contracts.dto;

namespace Starcloud.Updater;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (!UpdaterProtocol.TryParse(args, out var request, out var error) || request is null)
        {
            Console.Error.WriteLine(error ?? "Invalid updater arguments.");
            return UpdaterProtocol.ExitFailure;
        }

        if (request.WaitProcessId is int processId)
        {
            var waitError = await WaitForProcessExitAsync(processId, UpdaterProtocol.WaitForParentTimeout)
                .ConfigureAwait(false);
            if (waitError is not null)
            {
                UpdaterResultFile.Write(
                    request.ResultFilePath,
                    new UpdaterResult(false, waitError, false, null));
                Console.Error.WriteLine(waitError);
                return UpdaterProtocol.ExitFailure;
            }
        }

        try
        {
            UpdateApplier.Apply(
                request.StagedDirectory,
                request.TargetDirectory,
                request.BackupDirectory);
        }
        catch (Exception ex)
        {
            UpdaterResultFile.Write(
                request.ResultFilePath,
                new UpdaterResult(false, ex.Message, false, null));
            Console.Error.WriteLine(ex);
            return UpdaterProtocol.ExitFailure;
        }

        var restartStarted = false;
        string? restartError = null;
        if (!string.IsNullOrWhiteSpace(request.RestartExecutablePath))
        {
            try
            {
                StartRestart(request);
                restartStarted = true;
            }
            catch (Exception ex)
            {
                restartError = ex.Message;
            }
        }

        UpdaterResultFile.Write(
            request.ResultFilePath,
            new UpdaterResult(true, null, restartStarted, restartError));

        if (restartError is not null)
        {
            Console.Error.WriteLine($"Update applied but restart failed: {restartError}");
            return UpdaterProtocol.ExitFailure;
        }

        return UpdaterProtocol.ExitSuccess;
    }

    private static async Task<string?> WaitForProcessExitAsync(int processId, TimeSpan timeout)
    {
        Process process;
        try
        {
            process = Process.GetProcessById(processId);
        }
        catch (ArgumentException)
        {
            return null;
        }

        using (process)
        {
            try
            {
                using var timeoutCts = new CancellationTokenSource(timeout);
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
                return null;
            }
            catch (OperationCanceledException)
            {
                return $"Timed out waiting for Kernel process {processId} to exit.";
            }
        }
    }

    private static void StartRestart(UpdaterRequest request)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.RestartExecutablePath!,
            WorkingDirectory = Path.GetFullPath(request.TargetDirectory),
            UseShellExecute = false,
        };
        foreach (var argument in request.RestartArguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start restarted Kernel process.");
        process.Dispose();
    }
}
