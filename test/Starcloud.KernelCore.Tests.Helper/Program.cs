
namespace Starcloud.KernelCore.Tests.Helper;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        // Helper 不直接引用 Zygote 工程，通过反射避免复制协议常量之外形成依赖。
        var mode = args.Length > 0 ? args[0] : "never-ready";
        switch (mode)
        {
            case "ready":
                Console.WriteLine("STARCLOUD_ZYGOTE_READY 1");
                Console.Out.Flush();
                await Task.Delay(Timeout.Infinite);
                return 0;
            case "exit-before-ready":
                Console.Error.WriteLine("boom");
                return 3;
            case "exits-after-ready":
                Console.WriteLine("STARCLOUD_ZYGOTE_READY 1");
                Console.Out.Flush();
                await Task.Delay(100);
                return 0;
            case "crash-after-ready":
                Console.WriteLine("STARCLOUD_ZYGOTE_READY 1");
                Console.Out.Flush();
                await Task.Delay(100);
                return 7;
            default:
                await Task.Delay(Timeout.Infinite);
                return 0;
        }
    }
}
