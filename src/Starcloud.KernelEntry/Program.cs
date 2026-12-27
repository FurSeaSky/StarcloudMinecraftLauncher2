using Starcloud.KernelCore.consts;
using Starcloud.KernelCore.dto;
using Starcloud.KernelCore.Update;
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
        LoggerOptions loggerOptions = new LoggerOptions()
        {
            WriteToConsole = true,
            MinimumLevel = LogLevel.Trace,
            WriteToFile = false
        };
        Logger.Logger.Instance.Configure(loggerOptions);
        var options = ParseArgs(args);
        if (options is null) return KernelExitCodes.InvalidArguments;
        Logger.Logger.Instance.Debug("Start Kernel Entry");
        
        using CancellationTokenSource cts = SetCancelledToken();
        Logger.Logger.Instance.Debug("CancelledToken set success");
        
        void Log(string message) => Logger.Logger.Instance.Info(message);
        KernelLauncher kernelLauncher = KernelLauncher.CreateDefault(options, Log);
        
        KernelLaunchResult result;
        try
        {
            result = await kernelLauncher.RunAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            return KernelExitCodes.Cancelled;
        }
        catch (Exception e)
        {
            Logger.Logger.Instance.Error("Kernel run failed.", e);
            return KernelExitCodes.ZygoteExitedUnexpectedly;
        }

        if (result.Error is not null)
        {
            Logger.Logger.Instance.Warn(result.Error);
        }
        return KernelExitCodes.FromOutcome(result.Outcome);
    }
}
