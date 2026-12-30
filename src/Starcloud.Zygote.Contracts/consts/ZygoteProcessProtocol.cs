namespace Starcloud.Zygote.Contracts.consts;

/// <summary>
/// Kernel 与 Zygote 之间的进程启动、IPC 端点参数与退出码契约。
/// </summary>
public static class ZygoteProcessProtocol
{
    public const int Version = 2;
    public const string DataRootOption = "--data-root";
    public const string IpcEndpointOption = "--ipc-endpoint";
    public const string NoLogFileOption = "--no-log-file";
    public const string KernelSource = "kernel";
    public const string ZygoteSource = "zygote";
    public const string HelloRequestType = "kernel.hello";
    public const string HelloResponseType = "zygote.ready";
    public const string ShutdownRequestType = "kernel.shutdown";
    public const string ShutdownResponseType = "zygote.shutdown";
}
