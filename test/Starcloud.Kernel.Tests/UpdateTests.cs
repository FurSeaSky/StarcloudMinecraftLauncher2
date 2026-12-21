using System.Net;
using System.Text;
using Starcloud.Kernel.KernelConsts;
using Starcloud.Kernel.KernelFeatures;
using Starcloud.Kernel.KernelFeatures.KernelUpdate;
using Xunit;

namespace Starcloud.Kernel.Tests;

public class UpdateTests
{
    private const string FixturePubHex = "3059301306072a8648ce3d020106082a8648ce3d0301070342000491a7a07dcedcf3fba1ac7352cf534e0789856d9112400795765e78bdd4d1643df9997badea8137e53a66258cfd9492c3a4c6cbbc1af412fc083e1356f27da272";
    private const string FixtureJson = "{\"version\":\"9.9.9\",\"notes\":\"n\",\"setup\":{\"file\":\"a.zip\",\"sha256\":\"00\",\"size\":1}}";
    private const string FixtureSig = "MEUCIC/5M9m0rY4uTTbEpj24CpIBuf49qzyApljO9aWvrafMAiEA6CfBrVUAS3rxs+B85j3u2lqVenv9TV5tnom0NT1tSCE=";

    [Fact]
    public void ManifestUrl_MapsChannels()
    {
        Assert.Equal("https://starcloudfur.cn/downloads/latest.json", KernelWebAddressConsts.ManifestUrl(KernelWebAddressConsts.UpdateType.LATEST).AbsoluteUri);
        Assert.Equal("https://starcloudfur.cn/downloads/latest-public-beta.json", KernelWebAddressConsts.ManifestUrl(KernelWebAddressConsts.UpdateType.LATEST_PUBLC_BETA).AbsoluteUri);
        Assert.Equal("https://starcloudfur.cn/downloads/latest-beta.json", KernelWebAddressConsts.ManifestUrl(KernelWebAddressConsts.UpdateType.LATEST_BETA).AbsoluteUri);
        Assert.Equal("https://starcloudfur.cn/downloads/latest-alpha.json", KernelWebAddressConsts.ManifestUrl(KernelWebAddressConsts.UpdateType.LATEST_ALPHA).AbsoluteUri);
        Assert.Equal("https://starcloudfur.cn/downloads/latest-pre-alpha.json", KernelWebAddressConsts.ManifestUrl(KernelWebAddressConsts.UpdateType.LATEST_PRE_ALPHA).AbsoluteUri);
    }

    [Fact]
    public void EcdsaVerifier_AcceptsFixture_RejectsTampered()
    {
        var verifier = new EcdsaManifestSignatureVerifier();
        Assert.True(verifier.Verify(FixturePubHex, FixtureJson, FixtureSig));
        Assert.False(verifier.Verify(FixturePubHex, FixtureJson + " ", FixtureSig));
        Assert.False(verifier.Verify(FixturePubHex, FixtureJson, "not-base64"));
    }

    [Fact]
    public async Task HttpSource_VerifiesManifest_AndFallsBackOn404()
    {
        var seen = new List<string>();
        var handler = new StubHandler(req =>
        {
            seen.Add(req.RequestUri!.AbsoluteUri);
            if (req.RequestUri.AbsolutePath.EndsWith("latest-beta.json"))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }
            if (req.RequestUri.AbsolutePath.EndsWith("latest.json.sig"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(FixtureSig) };
            }
            if (req.RequestUri.AbsolutePath.EndsWith("latest.json"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("\uFEFF" + FixtureJson) };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var source = new HttpUpdateManifestSource(new HttpClient(handler), FixturePubHex);
        var result = await source.FetchAsync(KernelWebAddressConsts.UpdateType.LATEST_BETA);
        Assert.True(result.FellBackToRelease);
        Assert.Equal("9.9.9", result.Manifest.Version);
        Assert.Equal("https://starcloudfur.cn/downloads/latest.json", result.ManifestUrl.AbsoluteUri);
        Assert.Contains("https://starcloudfur.cn/downloads/latest-beta.json", seen);
        Assert.Equal("https://starcloudfur.cn/downloads/latest.json.sig", seen[^1]);
    }

    [Fact]
    public async Task HttpSource_RejectsBadSignature()
    {
        var handler = new StubHandler(req =>
            req.RequestUri!.AbsolutePath.EndsWith(".sig")
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("AAAA") }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(FixtureJson) });
        var source = new HttpUpdateManifestSource(new HttpClient(handler), FixturePubHex);
        await Assert.ThrowsAsync<InvalidDataException>(() => source.FetchAsync(KernelWebAddressConsts.UpdateType.LATEST));
    }

    [Theory]
    [InlineData("1.2.4", "1.2.3", true)]
    [InlineData("1.2.3", "1.2.3", false)]
    [InlineData("1.10.0", "1.9.9", true)]
    [InlineData("v2.0.0-beta.1", "1.9.9", true)]
    [InlineData("1.2.3", "2.0.0", false)]
    [InlineData("bad", "1.0.0", false)]
    public void VersionComparer_ComparesSemVerLikeOriginal(string candidate, string current, bool expected)
    {
        Assert.Equal(expected, UpdateVersionComparer.IsNewer(candidate, current));
    }

    [Fact]
    public async Task CheckUpdate_ReportsNewerVersion()
    {
        var source = new FakeManifestSource(new UpdateManifestFetchResult(
            new UpdateManifest { Version = "1.1.0", Notes = "x" },
            new Uri("https://example.test/latest.json"),
            false));
        var checker = new CheckUpdate(source, () => "1.0.0");
        var result = await checker.CheckAsync(KernelWebAddressConsts.UpdateType.LATEST);
        Assert.True(result.HasUpdate);
        Assert.Equal("1.0.0", result.CurrentVersion);
    }

    [Fact]
    public void ArtifactVerifier_RejectsInvalidMetadataAndMismatch()
    {
        var path = Path.Combine(Path.GetTempPath(), "starcloud-kernel-test-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(path, "hello");
        try
        {
            Assert.Throws<InvalidDataException>(() => UpdateArtifactVerifier.Verify(path, new UpdateArtifact { File = "a", Sha256 = new string('0', 64), Size = 0 }));
            Assert.Throws<InvalidDataException>(() => UpdateArtifactVerifier.Verify(path, new UpdateArtifact { File = "a", Sha256 = "00", Size = 5 }));
            Assert.Throws<InvalidDataException>(() => UpdateArtifactVerifier.Verify(path, new UpdateArtifact { File = "a", Sha256 = new string('0', 64), Size = 5 }));
            Assert.Throws<InvalidDataException>(() => UpdateArtifactVerifier.Verify(path, new UpdateArtifact { File = "a", Sha256 = new string('0', 64), Size = 4 }));
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            UpdateArtifactVerifier.Verify(path, new UpdateArtifact { File = "a", Sha256 = hash, Size = 5 });
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private sealed class FakeManifestSource(UpdateManifestFetchResult result) : IUpdateManifestSource
    {
        public Task<UpdateManifestFetchResult> FetchAsync(KernelWebAddressConsts.UpdateType type, CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }
}
