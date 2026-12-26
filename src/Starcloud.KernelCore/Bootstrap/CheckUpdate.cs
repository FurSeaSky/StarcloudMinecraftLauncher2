using System.Net.Http;
using System.Text.Json;
using Starcloud.KernelCore.Bootstrap.enums;

namespace Starcloud.KernelCore.Bootstrap;
public sealed class CheckUpdate
{
    private readonly Uri _manifestUri;
    private readonly HttpClient _httpClient;
    private readonly Version _currentVersion;

    public CheckUpdate(
        string url,
        string currentVersion,
        HttpClient httpClient)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException(
                "Update manifest URL must be a valid HTTPS URL.",
                nameof(url));
        }

        if (!Version.TryParse(currentVersion, out var version))
        {
            throw new ArgumentException(
                "Invalid current version.",
                nameof(currentVersion));
        }

        _manifestUri = uri;
        _currentVersion = version;
        _httpClient = httpClient;
    }

    public async Task<UpdateCheckResult> CheckAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var json = await _httpClient.GetStringAsync(
                _manifestUri,
                cancellationToken);

            var manifest = JsonSerializer.Deserialize<UpdateManifest>(json)
                ?? throw new InvalidDataException(
                    "Update manifest is empty.");

            if (!Version.TryParse(manifest.Version, out var targetVersion))
                throw new InvalidDataException("Invalid target version.");

            if (!Version.TryParse(
                    manifest.MinimumAllowedVersion,
                    out var minimumVersion))
                throw new InvalidDataException(
                    "Invalid minimum allowed version.");

            if (manifest.Component != UpdateComponent.Kernel)
                throw new InvalidDataException(
                    "Unexpected update component.");

            if (minimumVersion > _currentVersion)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.MandatoryUpdate,
                    manifest,
                    null);
            }

            if (targetVersion <= _currentVersion)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.UpToDate,
                    null,
                    null);
            }

            var mandatory =
                manifest.Severity is UpdateSeverity.Required
                    or UpdateSeverity.Hotfix;

            return new UpdateCheckResult(
                mandatory
                    ? UpdateCheckStatus.MandatoryUpdate
                    : UpdateCheckStatus.UpdateAvailable,
                manifest,
                null);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.Failed,
                null,
                ex.Message);
        }
    }
}