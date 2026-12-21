using System.Net;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using Starcloud.Kernel.KernelConsts;

namespace Starcloud.Kernel.KernelFeatures.KernelUpdate;

public interface IUpdateManifestSource
{
    Task<UpdateManifestFetchResult> FetchAsync(KernelWebAddressConsts.UpdateType type, CancellationToken cancellationToken = default);
}

public interface IManifestSignatureVerifier
{
    bool Verify(string publicKeyHex, string json, string signatureBase64);
}

public sealed class EcdsaManifestSignatureVerifier : IManifestSignatureVerifier
{
    public bool Verify(string publicKeyHex, string json, string signatureBase64)
    {
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromHexString(publicKeyHex), out _);
            return ecdsa.VerifyData(
                Encoding.UTF8.GetBytes(json),
                Convert.FromBase64String(signatureBase64),
                System.Security.Cryptography.HashAlgorithmName.SHA256,
                System.Security.Cryptography.DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (Exception ex) when (ex is FormatException or System.Security.Cryptography.CryptographicException)
        {
            return false;
        }
    }
}

public sealed class HttpUpdateManifestSource : IUpdateManifestSource
{
    public const string DefaultManifestSigningPublicKeyHex =
        "3059301306072a8648ce3d020106082a8648ce3d030107034200048cd2f43fccc42cd82aa65a71710f3116c9e46f335558c62486e5b92a41b3c1bf92ae4075f2eabd60202057842850eefe71fecaf5bd10e3faf80e05e2a9a24278";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _http;
    private readonly IManifestSignatureVerifier _verifier;
    private readonly string _publicKeyHex;
    private readonly Func<KernelWebAddressConsts.UpdateType, Uri> _manifestUrl;

    public HttpUpdateManifestSource(
        HttpClient http,
        string publicKeyHex = DefaultManifestSigningPublicKeyHex,
        IManifestSignatureVerifier? verifier = null,
        Func<KernelWebAddressConsts.UpdateType, Uri>? manifestUrl = null)
    {
        _http = http;
        _publicKeyHex = publicKeyHex;
        _verifier = verifier ?? new EcdsaManifestSignatureVerifier();
        _manifestUrl = manifestUrl ?? KernelWebAddressConsts.ManifestUrl;
    }

    public async Task<UpdateManifestFetchResult> FetchAsync(KernelWebAddressConsts.UpdateType type, CancellationToken cancellationToken = default)
    {
        var requestedUrl = _manifestUrl(type);
        var (json, actualUrl, fellBack) = await GetManifestJsonAsync(requestedUrl, type, cancellationToken);

        var signatureResponse = await _http.GetAsync(new Uri(actualUrl.AbsoluteUri + ".sig"), cancellationToken);
        signatureResponse.EnsureSuccessStatusCode();
        var signature = (await signatureResponse.Content.ReadAsStringAsync(cancellationToken)).Trim();
        if (!_verifier.Verify(_publicKeyHex, json, signature))
        {
            throw new InvalidDataException("更新源签名校验失败：清单可能被篡改，已拒绝本次更新");
        }

        var manifest = JsonSerializer.Deserialize<UpdateManifest>(json, JsonOptions)
            ?? throw new InvalidDataException("清单为空");
        return new UpdateManifestFetchResult(manifest, actualUrl, fellBack);
    }

    private async Task<(string Json, Uri ActualUrl, bool FellBack)> GetManifestJsonAsync(
        Uri requestedUrl,
        KernelWebAddressConsts.UpdateType type,
        CancellationToken cancellationToken)
    {
        var response = await _http.GetAsync(requestedUrl, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound
            && type != KernelWebAddressConsts.UpdateType.LATEST
            && !requestedUrl.AbsoluteUri.EndsWith("/latest.json", StringComparison.Ordinal))
        {
            var fallbackUrl = _manifestUrl(KernelWebAddressConsts.UpdateType.LATEST);
            response.Dispose();
            response = await _http.GetAsync(fallbackUrl, cancellationToken);
            response.EnsureSuccessStatusCode();
            return (await ReadManifestTextAsync(response, cancellationToken), fallbackUrl, true);
        }

        response.EnsureSuccessStatusCode();
        return (await ReadManifestTextAsync(response, cancellationToken), requestedUrl, false);
    }

    private static async Task<string> ReadManifestTextAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        return text.TrimStart('\uFEFF');
    }
}

public sealed class UpdateArtifactVerifier
{
    public static void Verify(string filePath, UpdateArtifact artifact)
    {
        if (artifact.Size <= 0)
        {
            throw new InvalidDataException("清单里的文件大小非法（必须为正数）");
        }

        var expected = artifact.Sha256?.Trim() ?? string.Empty;
        if (expected.Length != 64 || !IsHex(expected))
        {
            throw new InvalidDataException("清单里的 SHA256 缺失或格式非法，已拒绝该更新包");
        }

        var info = new FileInfo(filePath);
        if (!info.Exists)
        {
            throw new InvalidDataException($"更新文件不存在：{filePath}");
        }

        if (info.Length != artifact.Size)
        {
            throw new InvalidDataException($"文件大小不匹配（期望 {artifact.Size}，实际 {info.Length}）");
        }

        using var stream = File.OpenRead(filePath);
        var actual = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"SHA256 校验失败（期望 {expected[..12]}…）");
        }
    }

    private static bool IsHex(string value) => value.All(c => char.IsAsciiHexDigit(c));
}

public static class UpdateVersionComparer
{
    public static bool IsNewer(string? candidate, string? current) =>
        TryParse(candidate, out var candidateVersion)
        && TryParse(current, out var currentVersion)
        && candidateVersion > currentVersion;

    public static bool TryParse(string? text, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var normalized = text.Trim().TrimStart('v', 'V');
        var cut = normalized.IndexOfAny(['-', '+']);
        if (cut >= 0)
        {
            normalized = normalized[..cut];
        }

        if (!Version.TryParse(normalized, out var parsed))
        {
            return false;
        }

        var build = Math.Max(parsed.Build, 0);
        var revision = Math.Max(parsed.Revision, 0);
        version = new Version(Math.Max(parsed.Major, 0), Math.Max(parsed.Minor, 0), build, revision);
        return true;
    }
}
