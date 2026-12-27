using System.Text.Json;
using Starcloud.KernelCore.Bootstrap.enums;

namespace Starcloud.KernelCore.Bootstrap;

public sealed class CheckUpdate
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly Uri _manifestUri;
    private readonly HttpClient _httpClient;
    private readonly Version _currentVersion;
    private readonly UpdateVerifier _verifier;
    private readonly string _currentPlatform;

    public CheckUpdate(
        string url,
        string currentVersion,
        HttpClient httpClient,
        UpdateVerifier? verifier = null,
        string? currentPlatform = null)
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
        _verifier = verifier ?? new UpdateVerifier();
        _currentPlatform = currentPlatform ?? PlatformInfo.Current;
    }

    public async Task<UpdateCheckResult> CheckAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var manifestJson = (await _httpClient.GetStringAsync(
                _manifestUri,
                cancellationToken)).TrimStart('\uFEFF');

            var signatureUri = new Uri(_manifestUri.AbsoluteUri + ".sig");
            var signature = (await _httpClient.GetStringAsync(
                signatureUri,
                cancellationToken)).Trim();

            if (!_verifier.VerifyManifestSignature(manifestJson, signature))
            {
                throw new InvalidDataException("更新清单签名校验失败，已拒绝本次更新。");
            }

            var manifest = JsonSerializer.Deserialize<UpdateManifest>(manifestJson, JsonOptions)
                ?? throw new InvalidDataException("Update manifest is empty.");

            var (targetVersion, minimumVersion) =
                _verifier.ValidateManifest(manifest, _currentPlatform);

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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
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
