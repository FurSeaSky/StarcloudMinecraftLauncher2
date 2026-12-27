using System.Security.Cryptography;
using System.Text;
using Starcloud.KernelCore.Bootstrap.enums;

namespace Starcloud.KernelCore.Bootstrap;

public sealed class UpdateVerifier
{
    public const string DefaultSigningPublicKeyHex =
        "3059301306072a8648ce3d020106082a8648ce3d030107034200048cd2f43fccc42cd82aa65a71710f3116c9e46f335558c62486e5b92a41b3c1bf92ae4075f2eabd60202057842850eefe71fecaf5bd10e3faf80e05e2a9a24278";

    private readonly string _publicKeyHex;

    public UpdateVerifier(string? publicKeyHex = null)
    {
        if (string.IsNullOrWhiteSpace(publicKeyHex))
        {
            _publicKeyHex = DefaultSigningPublicKeyHex;
            return;
        }

        try
        {
            _ = Convert.FromHexString(publicKeyHex);
        }
        catch (FormatException ex)
        {
            throw new ArgumentException("Update signing public key must be valid hex.", nameof(publicKeyHex), ex);
        }

        _publicKeyHex = publicKeyHex;
    }

    public bool VerifyManifestSignature(string manifestJson, string signatureBase64)
    {
        if (string.IsNullOrWhiteSpace(manifestJson) || string.IsNullOrWhiteSpace(signatureBase64))
        {
            return false;
        }

        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromHexString(_publicKeyHex), out _);
            return ecdsa.VerifyData(
                Encoding.UTF8.GetBytes(manifestJson),
                Convert.FromBase64String(signatureBase64.Trim()),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return false;
        }
    }

    public (Version TargetVersion, Version MinimumVersion) ValidateManifest(
        UpdateManifest manifest,
        string currentPlatform)
    {
        if (manifest.Component is not null && !Enum.IsDefined(manifest.Component.Value))
        {
            throw new InvalidDataException("Invalid update component.");
        }

        if (manifest.Component is not null && manifest.Component != UpdateComponent.Kernel)
        {
            throw new InvalidDataException("Unexpected update component.");
        }

        if (manifest.Severity is not null && !Enum.IsDefined(manifest.Severity.Value))
        {
            throw new InvalidDataException("Invalid update severity.");
        }

        if (!Version.TryParse(manifest.Version, out var targetVersion))
        {
            throw new InvalidDataException("Invalid target version.");
        }

        var minimumVersion = new Version();
        if (!string.IsNullOrWhiteSpace(manifest.MinimumAllowedVersion)
            && !Version.TryParse(manifest.MinimumAllowedVersion, out minimumVersion))
        {
            throw new InvalidDataException("Invalid minimum allowed version.");
        }

        if (manifest.TargetPlatform is not null
            && !PlatformInfo.IsCompatible(manifest.TargetPlatform, currentPlatform))
        {
            throw new InvalidDataException(
                $"Update target platform '{manifest.TargetPlatform}' is not compatible with '{currentPlatform}'.");
        }

        if (!Uri.TryCreate(manifest.DownloadUrl, UriKind.Absolute, out var downloadUri)
            || downloadUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidDataException("Update download URL must be a valid HTTPS absolute URL.");
        }

        if (manifest.Size <= 0)
        {
            throw new InvalidDataException("Update package size must be positive.");
        }

        if (!IsValidSha256(manifest.Sha256))
        {
            throw new InvalidDataException("Update package SHA256 is missing or invalid.");
        }

        return (targetVersion, minimumVersion);
    }

    public void VerifyArtifact(string filePath, UpdateManifest manifest)
    {
        if (manifest.Size <= 0)
        {
            throw new InvalidDataException("Update package size must be positive.");
        }

        if (!IsValidSha256(manifest.Sha256))
        {
            throw new InvalidDataException("Update package SHA256 is missing or invalid.");
        }

        var info = new FileInfo(filePath);
        if (!info.Exists)
        {
            throw new InvalidDataException($"Update package not found: {filePath}");
        }

        if (info.Length != manifest.Size)
        {
            throw new InvalidDataException(
                $"Update package size mismatch (expected {manifest.Size}, actual {info.Length}).");
        }

        using var stream = File.OpenRead(filePath);
        var actualHash = Convert.ToHexString(SHA256.HashData(stream));
        if (!string.Equals(actualHash, manifest.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Update package SHA256 mismatch.");
        }
    }

    public static bool IsValidSha256(string? sha256)
    {
        var value = sha256?.Trim();
        return value is { Length: 64 } && value.All(char.IsAsciiHexDigit);
    }
}
