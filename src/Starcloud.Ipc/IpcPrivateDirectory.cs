namespace Starcloud.Ipc;

internal static class IpcPrivateDirectory
{
    private const UnixFileMode PrivateDirectoryMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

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
            // 新建目录时即应用最小权限，随后再校正预先存在目录的权限。
            Directory.CreateDirectory(fullPath, PrivateDirectoryMode);
        }

        var directory = new DirectoryInfo(fullPath);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0 || directory.LinkTarget is not null)
        {
            throw new UnauthorizedAccessException($"IPC 目录不能是符号链接或其他 reparse point：{fullPath}");
        }

        // Unix 权限必须对新建目录和预先存在的目录一视同仁。
        // Windows ACL 仍由父目录继承；部署方必须确保 DataRoot ACL 仅授权可信主体。
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(fullPath, PrivateDirectoryMode);
        }
    }
}
