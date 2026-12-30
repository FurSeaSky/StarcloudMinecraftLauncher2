using System.Text;
using Starcloud.Ipc.exception;

namespace Starcloud.Ipc;

public static class IpcSocketPath
{
    // Leave headroom below the platform sockaddr_un limit (108 bytes on Linux
    // and Windows; macOS has a smaller limit). Count encoded bytes, not UTF-16 chars.
    public const int MaxPathLength = 100;

    public static bool FitsPlatformLimit(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Encoding.UTF8.GetByteCount(path) <= MaxPathLength;
    }

    public static string CreateTemporary(string prefix)
    {
        var safePrefix = string.IsNullOrWhiteSpace(prefix) ? "scipc" : prefix;
        var invalid = Path.GetInvalidFileNameChars();
        safePrefix = new string(safePrefix
            .Where(character => !invalid.Contains(character) && character != '/' && character != '\\')
            .Take(12)
            .ToArray());
        if (string.IsNullOrWhiteSpace(safePrefix))
        {
            safePrefix = "scipc";
        }

        var fileName = $"{safePrefix}-{Environment.ProcessId}-{Guid.NewGuid():N}.sock";
        var path = Path.Combine(Path.GetTempPath(), fileName);
        if (FitsPlatformLimit(path))
        {
            return path;
        }

        // Deep TMPDIR values are common on macOS. Windows user temp paths can
        // also be long; use a short per-user directory instead of a Unix-only /tmp.
        var shortRoot = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".starcloud-ipc")
            : OperatingSystem.IsMacOS()
                ? "/private/tmp"
                : "/tmp";
        path = Path.Combine(shortRoot, fileName);
        if (!FitsPlatformLimit(path))
        {
            throw new IpcTransportException(
                $"无法生成符合 Unix Domain Socket 路径限制的临时端点：{path}");
        }

        return path;
    }
}
