using Starcloud.KernelCore.consts;
using Starcloud.KernelCore.dto;
using Starcloud.KernelCore.Update;
using Starcloud.Zygote.Contracts.dto;
using Starcloud.Logger;
using Starcloud.Logger.dto;
using Starcloud.Logger.@enum;

namespace Starcloud.KernelEntry;

internal static class Program
{
    private static KernelStartupOptions? ParseArgs(string[] args)
    {
        KernelStartupOptions options;
        try
        {
            options = KernelStartupOptions.Resolve(
                args,
                AppContext.BaseDirectory,
                Environment.GetEnvironmentVariable("STARCLOUD_DATA_ROOT"),
                Environment.GetEnvironmentVariable("STARCLOUD_ZYGOTE_PATH"),
                Environment.GetEnvironmentVariable("STARCLOUD_UPDATER_PATH"));
        }
        catch (ArgumentException e)
        {
            Logger.Logger.Instance.Error(e.Message, e);
            return null;
        }
        return options;
    }

    private static CancellationTokenSource SetCancelledToken()
    {
        CancellationTokenSource cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };
        return cts;
    }
    public static async Task<int> Main(string[] args)
    {
        var logger = Logger.Logger.Instance;
        // 参数解析前还不知道 dataRoot，先只输出控制台。
        logger.Configure(new LoggerOptions
        {
            WriteToConsole = true,
            MinimumLevel = LogLevel.Trace,
            WriteToFile = false
        });
        var options = ParseArgs(args);
        if (options is null) return KernelExitCodes.InvalidArguments;

        logger.Configure(new LoggerOptions
        {
            WriteToConsole = true,
            MinimumLevel = LogLevel.Trace,
            WriteToFile = true,
            LogDirectory = Path.Combine(options.DataRoot, "logs"),
        });
        logger.Debug("Start Kernel Entry");

        using CancellationTokenSource cts = SetCancelledToken();
        logger.Debug("CancelledToken set success");

        void Log(string message) => logger.Info(message);
        void ForwardZygoteOutput(ZygoteProcessOutputLine line) =>
            logger.LogRaw(line.IsStandardError ? LogLevel.Error : LogLevel.Info, line.Text);

        int exitCode;
        try
        {
            KernelLauncher kernelLauncher = KernelLauncher.CreateDefault(options, Log, ForwardZygoteOutput);
            KernelLaunchResult result = await kernelLauncher.RunAsync(cts.Token);
            if (result.Error is not null)
            {
                logger.Warn(result.Error);
            }
            exitCode = KernelExitCodes.FromOutcome(result.Outcome);
        }
        catch (OperationCanceledException)
        {
            exitCode = KernelExitCodes.Cancelled;
        }
        catch (Exception e)
        {
            logger.Error("Kernel run failed.", e);
            exitCode = KernelExitCodes.ZygoteExitedUnexpectedly;
        }
        finally
        {
            await logger.FlushAsync();
        }

        return exitCode;
    }
}
