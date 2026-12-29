namespace Starcloud.Ipc;

public static class IpcSocketPath
{
    public const int MaxPathLength = 100;

    public static bool FitsPlatformLimit(string path)
    {
        return OperatingSystem.IsWindows() || path.Length <= MaxPathLength;
    }

    public static string CreateTemporary(string prefix)
    {
        var safePrefix = string.IsNullOrWhiteSpace(prefix) ? "starcloud-ipc" : prefix;
        var fileName = $"{safePrefix}-{Environment.ProcessId}-{Guid.NewGuid():N}.sock";
        var path = Path.Combine(Path.GetTempPath(), fileName);

        // Unix domain socket 路径长度有限，过长的 TMPDIR 回退到 /tmp。
        if (!FitsPlatformLimit(path))
        {
            path = Path.Combine("/tmp", fileName);
        }

        return path;
    }
}
