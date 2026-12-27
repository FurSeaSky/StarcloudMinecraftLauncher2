namespace Starcloud.Updater;

public static class UpdateApplier
{
    public static void Apply(string stagedDirectory, string targetDirectory, string backupDirectory)
    {
        if (!Directory.Exists(stagedDirectory))
        {
            throw new DirectoryNotFoundException($"Staged update directory not found: {stagedDirectory}");
        }

        var stagedRoot = Path.GetFullPath(stagedDirectory);
        var targetRoot = Path.GetFullPath(targetDirectory);
        var backupRoot = Path.GetFullPath(backupDirectory);

        Directory.CreateDirectory(targetRoot);
        if (Directory.Exists(backupRoot))
        {
            Directory.Delete(backupRoot, recursive: true);
        }

        Directory.CreateDirectory(backupRoot);

        var stagedFiles = Directory
            .EnumerateFiles(stagedRoot, "*", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        var backedUpFiles = new List<string>();
        var addedFiles = new List<string>();

        try
        {
            foreach (var stagedFile in stagedFiles)
            {
                var relativePath = Path.GetRelativePath(stagedRoot, stagedFile);
                var targetPath = ResolveSafePath(targetRoot, relativePath);
                var backupPath = ResolveSafePath(backupRoot, relativePath);

                Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

                if (File.Exists(targetPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
                    File.Copy(targetPath, backupPath, overwrite: true);
                    backedUpFiles.Add(relativePath);
                }
                else
                {
                    addedFiles.Add(relativePath);
                }

                File.Copy(stagedFile, targetPath, overwrite: true);
            }
        }
        catch
        {
            Rollback(targetRoot, backupRoot, backedUpFiles, addedFiles);
            throw;
        }
    }

    private static string ResolveSafePath(string root, string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal)
            && !string.Equals(fullPath, root, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Staged update path escapes target directory: {relativePath}");
        }

        return fullPath;
    }

    private static void Rollback(
        string targetRoot,
        string backupRoot,
        IReadOnlyList<string> backedUpFiles,
        IReadOnlyList<string> addedFiles)
    {
        foreach (var relativePath in backedUpFiles)
        {
            try
            {
                var targetPath = ResolveSafePath(targetRoot, relativePath);
                var backupPath = ResolveSafePath(backupRoot, relativePath);
                if (File.Exists(backupPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                    File.Copy(backupPath, targetPath, overwrite: true);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        foreach (var relativePath in addedFiles)
        {
            try
            {
                var targetPath = ResolveSafePath(targetRoot, relativePath);
                if (File.Exists(targetPath))
                {
                    File.Delete(targetPath);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
