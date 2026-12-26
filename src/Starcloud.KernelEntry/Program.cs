using Starcloud.KernelCore.Update;
using Starcloud.Logger;

namespace Starcloud.KernelEntry;

internal static class Program
{

    private static void ParseArgs(string[] args)
    {
        if (args.Length <= 0) return;
        if (args.Length % 2 != 0) throw new ArgumentException("Argument can't be odd number.");
    }            
    public static void Main(string[] args)
    {
        LoggerOptions loggerOptions = new LoggerOptions()
        {
            WriteToConsole = true,
            MinimumLevel = LogLevel.Trace,
            WriteToFile = false
        };
        Logger.Logger.Instance.Configure(loggerOptions);
        
        try
        {
            ParseArgs(args);
        }
        catch (ArgumentException e)
        {
            Logger.Logger.Instance.Error(e.Message,e);
        }
        
        Logger.Logger.Instance.Debug("Start Kernel Entry");
        KernelLauncher kernelLauncher = new KernelLauncher();
        kernelLauncher.Run();
    }
}