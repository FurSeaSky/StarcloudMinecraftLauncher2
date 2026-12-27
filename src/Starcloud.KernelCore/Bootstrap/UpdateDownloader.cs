namespace Starcloud.KernelCore.Bootstrap;

public sealed class UpdateDownloader
{
    private readonly HttpClient _httpClient;

    public UpdateDownloader(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task DownloadAsync(
        Uri downloadUri,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        if (downloadUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException($"Update package URL must use HTTPS: {downloadUri}");
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(destinationPath));
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var response = await _httpClient.GetAsync(
            downloadUri,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var target = File.Create(destinationPath);
        await source.CopyToAsync(target, cancellationToken);
    }
}
