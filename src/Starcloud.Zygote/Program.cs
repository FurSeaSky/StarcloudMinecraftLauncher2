using Starcloud.Zygote.Contracts;

namespace Starcloud.Zygote;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        string? dataRoot = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == ZygoteProcessProtocol.DataRootOption && i + 1 < args.Length)
            {
                dataRoot = args[++i];
            }
        }

        _ = dataRoot;

        // 当前仅实现进程就绪握手，插件系统尚未实现。
        Console.WriteLine(ZygoteProcessProtocol.ReadyLine);
        Console.Out.Flush();

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        try
        {
            await Task.Delay(Timeout.Infinite, cts.Token);
        }
        catch (OperationCanceledException)
        {
        }

        return 0;
    }
}
