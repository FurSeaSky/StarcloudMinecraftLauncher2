using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Starcloud.KernelCore.Bootstrap;
using Starcloud.KernelCore.Bootstrap.enums;

namespace Starcloud.KernelCore.Tests;

internal static class UpdateManifestTestHelper
{
    public static string Platform => PlatformInfo.Current;

    public static (string PublicKeyHex, string Json, string Signature) CreateSignedManifest(
        UpdateManifest manifest,
        string? publicKeyHex = null)
    {
        using var ecdsa = publicKeyHex is null ? ECDsa.Create(ECCurve.NamedCurves.nistP256) : CreateFromPublicKey(publicKeyHex);
        if (publicKeyHex is null)
        {
            publicKeyHex = Convert.ToHexString(ecdsa.ExportSubjectPublicKeyInfo());
        }

        var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });
        var signature = Convert.ToBase64String(ecdsa.SignData(
            Encoding.UTF8.GetBytes(json),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.Rfc3279DerSequence));
        return (publicKeyHex, json, signature);
    }

    public static UpdateManifest CreateManifest(
        string version = "2.0.0",
        UpdateSeverity severity = UpdateSeverity.Hotfix,
        string minimumAllowedVersion = "1.0.0",
        string downloadUrl = "https://updates.example.test/kernel-2.0.0.zip",
        string sha256 = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
        long size = 100,
        string? targetPlatform = null) => new(
        version,
        UpdateComponent.Kernel,
        severity,
        minimumAllowedVersion,
        downloadUrl,
        sha256,
        size,
        "notes",
        targetPlatform ?? Platform);

    public static byte[] CreateZipBytes(params (string Path, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            foreach (var (path, content) in entries)
            {
                var entry = archive.CreateEntry(path);
                using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
                writer.Write(content);
            }
        }

        return stream.ToArray();
    }

    public static string Sha256Hex(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static string HelperExecutablePath() =>
        Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";

    public static string HelperAssemblyPath() =>
        Path.Combine(AppContext.BaseDirectory, "Starcloud.KernelCore.Tests.Helper.dll");

    public static string[] HelperArguments(params string[] arguments) =>
        new[] { HelperAssemblyPath() }.Concat(arguments).ToArray();

    public static string UpdaterExecutablePath()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Starcloud.Updater");
        return File.Exists(path) ? path : path + ".exe";
    }

    private static ECDsa CreateFromPublicKey(string publicKeyHex)
    {
        var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(Convert.FromHexString(publicKeyHex), out _);
        return ecdsa;
    }
}

internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

    public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken) =>
        Task.FromResult(_respond(request));
}
