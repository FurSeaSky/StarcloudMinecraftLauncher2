using Starcloud.Ipc;
using Starcloud.Zygote.Contracts;
using Starcloud.Zygote.Contracts.consts;

namespace Starcloud.Zygote.Bootstrap;

public sealed record ZygoteStartupOptions(
    string DataRoot,
    string KernelIpcEndpoint,
    string PluginIpcEndpoint,
    bool WriteLogFile = true)
{
    public const string PluginIpcEndpointOption = "--plugin-ipc-endpoint";

    public static bool TryParse(
        IReadOnlyList<string> args,
        out ZygoteStartupOptions? options,
        out string? error)
    {
        options = null;
        error = null;
        string? dataRoot = null;
        string? kernelEndpoint = null;
        string? pluginEndpoint = null;
        var writeLogFile = true;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, ZygoteProcessProtocol.NoLogFileOption, StringComparison.Ordinal))
            {
                writeLogFile = false;
                continue;
            }

            if (arg is ZygoteProcessProtocol.DataRootOption
                or ZygoteProcessProtocol.IpcEndpointOption
                or PluginIpcEndpointOption)
            {
                if (i + 1 >= args.Count || string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    error = $"参数 {arg} 缺少取值。";
                    return false;
                }

                var value = args[++i];
                switch (arg)
                {
                    case ZygoteProcessProtocol.DataRootOption:
                        dataRoot = value;
                        break;
                    case ZygoteProcessProtocol.IpcEndpointOption:
                        kernelEndpoint = value;
                        break;
                    default:
                        pluginEndpoint = value;
                        break;
                }

                continue;
            }

            error = $"未知参数：{arg}";
            return false;
        }

        if (string.IsNullOrWhiteSpace(dataRoot))
        {
            error = $"缺少参数：{ZygoteProcessProtocol.DataRootOption}";
            return false;
        }

        if (string.IsNullOrWhiteSpace(kernelEndpoint))
        {
            error = $"缺少参数：{ZygoteProcessProtocol.IpcEndpointOption}";
            return false;
        }

        var resolvedDataRoot = Path.GetFullPath(dataRoot);
        var resolvedPluginEndpoint = string.IsNullOrWhiteSpace(pluginEndpoint)
            ? ResolveDefaultPluginEndpoint(resolvedDataRoot)
            : Path.GetFullPath(pluginEndpoint);
        if (!IpcSocketPath.FitsPlatformLimit(resolvedPluginEndpoint))
        {
            error = $"插件 IPC 端点路径过长（{resolvedPluginEndpoint.Length} 字符，最多 {IpcSocketPath.MaxPathLength}）：{resolvedPluginEndpoint}";
            return false;
        }
        options = new ZygoteStartupOptions(resolvedDataRoot, Path.GetFullPath(kernelEndpoint), resolvedPluginEndpoint, writeLogFile);
        return true;
    }

    private static string ResolveDefaultPluginEndpoint(string dataRoot)
    {
        var preferred = Path.Combine(dataRoot, "ipc", "plugin-ipc.sock");
        // Unix domain socket 路径有长度上限，深层数据目录回退到临时短路径，插件通过环境变量获知端点。
        return IpcSocketPath.FitsPlatformLimit(preferred)
            ? preferred
            : IpcSocketPath.CreateTemporary("starcloud-plugin");
    }
}
