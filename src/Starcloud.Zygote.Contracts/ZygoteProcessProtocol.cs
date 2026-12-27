namespace Starcloud.Zygote.Contracts;

/// <summary>
/// Kernel 与 Zygote 之间的最小进程启动与就绪握手契约，不依赖 Zygote 内部实现。
/// </summary>
public static class ZygoteProcessProtocol
{
    public const int Version = 1;
    public const string ReadyMarker = "STARCLOUD_ZYGOTE_READY";
    public const string DataRootOption = "--data-root";

    public static string ReadyLine { get; } = $"{ReadyMarker} {Version}";

    public static bool IsReadyLine(string? line) =>
        string.Equals(line?.Trim(), ReadyLine, StringComparison.Ordinal);
}
