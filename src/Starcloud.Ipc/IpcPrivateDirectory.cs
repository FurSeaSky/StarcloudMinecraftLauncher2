namespace Starcloud.Ipc;

internal static class IpcPrivateDirectory
{
    private const UnixFileMode PrivateDirectoryMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private const UnixFileMode SharedTemporaryDirectoryMode =
        UnixFileMode.OtherWrite | UnixFileMode.StickyBit;

    public static void Ensure(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(fullPath);
        }
        else
        {
            // 新建目录时即应用最小权限；已有目录的权限在检查后再决定是否校正。
            Directory.CreateDirectory(fullPath, PrivateDirectoryMode);
        }

        var directory = new DirectoryInfo(fullPath);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0 || directory.LinkTarget is not null)
        {
            throw new UnauthorizedAccessException($"IPC 目录不能是符号链接或其他 reparse point：{fullPath}");
        }

        if (OperatingSystem.IsWindows())
        {
            // Windows ACL 仍由父目录继承；部署方必须确保 DataRoot ACL 仅授权可信主体。
            return;
        }

        var currentMode = File.GetUnixFileMode(fullPath);

        // /tmp 等共享临时目录通常由 sticky bit + other-write 保护。
        // 不能擅自 chmod 调用方提供的共享父目录；IPC backing file/socket 本身仍须为 0600。
        // 专用 IPC 目录（包括已存在目录）则统一收紧为 0700。
        var isSharedTemporaryDirectory =
            (currentMode & SharedTemporaryDirectoryMode) == SharedTemporaryDirectoryMode;
        if (!isSharedTemporaryDirectory)
        {
            File.SetUnixFileMode(fullPath, PrivateDirectoryMode);
        }
    }
}
