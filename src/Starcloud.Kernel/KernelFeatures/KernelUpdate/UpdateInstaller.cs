using System.Text.Json;
using System.IO.Compression;
using Starcloud.Kernel.KernelConsts;
using Starcloud.Kernel.Supervision;

namespace Starcloud.Kernel.KernelFeatures.KernelUpdate;

public sealed record StagedUpdate(
    string Version,
    string StagingDirectory,
    string PackagePath,
    string Sha256,
    long Size);

public interface IKernelUpdateInstaller
{
    Task<StagedUpdate> DownloadAndStageAsync(UpdateCheckResult update, CancellationToken cancellationToken = default);
}

public sealed record PendingUpdate(string Version, string StagingDirectory, DateTimeOffset StagedAt);

public interface IPendingUpdateStore
{
    string StagingRoot { get; }
    PendingUpdate? ReadPending();
    void WritePending(PendingUpdate pending);
    void Clear();
    void ActivateStaged(string stagingDirectory, string targetDirectory);
    void Rollback(string targetDirectory, string backupDirectory);
}

public sealed class PendingUpdateStore : IPendingUpdateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _dataRoot;

    public PendingUpdateStore(string dataRoot) => _dataRoot = dataRoot;

    public string StagingRoot => Path.Combine(_dataRoot, "staging");

    private string PendingPath => Path.Combine(StagingRoot, "pending.json");

    public PendingUpdate? ReadPending()
    {
        if (!File.Exists(PendingPath))
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize<PendingUpdate>(File.ReadAllText(PendingPath), JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void WritePending(PendingUpdate pending)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PendingPath)!);
        File.WriteAllText(PendingPath, JsonSerializer.Serialize(pending, JsonOptions));
    }

    public void Clear()
    {
        if (File.Exists(PendingPath))
        {
            File.Delete(PendingPath);
        }
    }

    public void ActivateStaged(string stagingDirectory, string targetDirectory)
    {
        if (!Directory.Exists(stagingDirectory))
        {
            throw new DirectoryNotFoundException($"更新暂存目录不存在：{stagingDirectory}");
        }

        if (File.Exists(targetDirectory))
        {
            File.Delete(targetDirectory);
        }
        else if (Directory.Exists(targetDirectory))
        {
            Directory.Delete(targetDirectory, recursive: true);
        }

        Directory.Move(stagingDirectory, targetDirectory);
    }

    public void Rollback(string targetDirectory, string backupDirectory)
    {
        if (Directory.Exists(backupDirectory))
        {
            if (Directory.Exists(targetDirectory))
            {
                Directory.Delete(targetDirectory, recursive: true);
            }
            Directory.Move(backupDirectory, targetDirectory);
        }
    }
}

public sealed class KernelUpdateInstaller : IKernelUpdateInstaller
{
    private readonly HttpClient _http;
    private readonly IPendingUpdateStore _store;

    public KernelUpdateInstaller(HttpClient http, IPendingUpdateStore store)
    {
        _http = http;
        _store = store;
    }

    public async Task<StagedUpdate> DownloadAndStageAsync(UpdateCheckResult update, CancellationToken cancellationToken = default)
    {
        var artifact = update.Manifest.Portable ?? update.Manifest.Setup
            ?? throw new InvalidDataException("更新清单没有提供可下载的更新包");
        var baseUri = update.ManifestUrl;
        var artifactUri = new Uri(baseUri, baseUri.AbsoluteUri.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? artifact.File
            : baseUri.AbsoluteUri.TrimEnd('/') + "/" + artifact.File);
        if (artifactUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException($"更新源必须使用 https：{artifactUri}");
        }

        var stagingRoot = Path.Combine(_store.StagingRoot, update.Manifest.Version);
        var packagePath = Path.Combine(stagingRoot, "package.zip");
        var extractDirectory = Path.Combine(stagingRoot, "content");
        if (Directory.Exists(stagingRoot))
        {
            Directory.Delete(stagingRoot, recursive: true);
        }
        Directory.CreateDirectory(stagingRoot);

        var partialPath = packagePath + ".part";
        await using (var httpStream = await _http.GetStreamAsync(artifactUri, cancellationToken))
        await using (var file = File.Create(partialPath))
        {
            await httpStream.CopyToAsync(file, cancellationToken);
        }

        UpdateArtifactVerifier.Verify(partialPath, artifact);
        File.Move(partialPath, packagePath, overwrite: true);

        ZipFile.ExtractToDirectory(packagePath, extractDirectory, overwriteFiles: true);
        _store.WritePending(new PendingUpdate(update.Manifest.Version, extractDirectory, DateTimeOffset.UtcNow));

        return new StagedUpdate(update.Manifest.Version, extractDirectory, packagePath, artifact.Sha256.ToLowerInvariant(), artifact.Size);
    }
}
