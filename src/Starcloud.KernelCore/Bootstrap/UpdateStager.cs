using System.IO.Compression;

namespace Starcloud.KernelCore.Bootstrap;

public sealed record StagedUpdate(
    string Version,
    string StagingDirectory,
    string PackagePath,
    string Sha256,
    long Size);

public sealed class UpdateStager
{
    private readonly UpdateDownloader _downloader;
    private readonly UpdateVerifier _verifier;
    private readonly string _stagingRoot;

    public UpdateStager(
        UpdateDownloader downloader,
        UpdateVerifier verifier,
        string stagingRoot)
    {
        _downloader = downloader;
        _verifier = verifier;
        _stagingRoot = Path.GetFullPath(stagingRoot);
    }

    public async Task<StagedUpdate> StageAsync(
        UpdateManifest manifest,
        CancellationToken cancellationToken = default)
    {
        var (targetVersion, _) = _verifier.ValidateManifest(manifest, PlatformInfo.Current);
        var stagingRoot = _stagingRoot;
        Directory.CreateDirectory(stagingRoot);

        var versionDirectory = ResolveSafePath(stagingRoot, targetVersion.ToString());
        var packagePath = Path.Combine(versionDirectory, "package.zip");
        var extractDirectory = Path.Combine(versionDirectory, "content");

        if (Directory.Exists(versionDirectory))
        {
            Directory.Delete(versionDirectory, recursive: true);
        }

        Directory.CreateDirectory(versionDirectory);
        try
        {
            var partialPath = packagePath + ".part";
            var downloadUri = new Uri(manifest.DownloadUrl, UriKind.Absolute);
            await _downloader.DownloadAsync(downloadUri, partialPath, cancellationToken);
            _verifier.VerifyArtifact(partialPath, manifest);
            File.Move(partialPath, packagePath, overwrite: true);

            ExtractArchive(packagePath, extractDirectory);
        }
        catch
        {
            if (Directory.Exists(versionDirectory))
            {
                Directory.Delete(versionDirectory, recursive: true);
            }

            throw;
        }

        return new StagedUpdate(
            targetVersion.ToString(),
            extractDirectory,
            packagePath,
            manifest.Sha256.Trim().ToLowerInvariant(),
            manifest.Size);
    }

    private static void ExtractArchive(string packagePath, string destinationDirectory)
    {
        var destinationRoot = Path.GetFullPath(destinationDirectory);
        Directory.CreateDirectory(destinationRoot);

        using var archive = ZipFile.OpenRead(packagePath);
        foreach (var entry in archive.Entries)
        {
            var destinationPath = ResolveSafePath(destinationRoot, entry.FullName);
            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
            {
                Directory.CreateDirectory(destinationPath);
                continue;
            }

            var parent = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrWhiteSpace(parent))
            {
                Directory.CreateDirectory(parent);
            }

            entry.ExtractToFile(destinationPath, overwrite: true);
        }
    }

    private static string ResolveSafePath(string root, string relativePath)
    {
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal)
            && !string.Equals(fullPath, root, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Update package path escapes staging directory: {relativePath}");
        }

        return fullPath;
    }
}
