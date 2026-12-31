using System.Net;
using Starcloud.KernelCore.Bootstrap;
using Starcloud.KernelCore.Bootstrap.enums;
using Xunit;
using static Starcloud.KernelCore.Tests.UpdateManifestTestHelper;

namespace Starcloud.KernelCore.Tests;

public sealed class CheckUpdateTests
{
    [Theory]
    [InlineData("http://updates.example.test/latest.json")]
    [InlineData("not-a-url")]
    [InlineData("/downloads")]
    public void Constructor_RejectsInvalidManifestUri(string url)
    {
        Assert.Throws<ArgumentException>(() =>
            new CheckUpdate(url, "1.0.0", new HttpClient()));
    }

    [Theory]
    [InlineData("lastest")]
    [InlineData("")]
    [InlineData("1.x.y")]
    public void Constructor_RejectsInvalidCurrentVersion(string version)
    {
        Assert.Throws<ArgumentException>(() =>
            new CheckUpdate("https://updates.example.test/latest.json", version, new HttpClient()));
    }

    [Fact]
    public async Task CheckAsync_VerifiesSignatureAndReportsMandatoryUpdate()
    {
        var manifest = CreateManifest(version: "2.0.0", severity: UpdateSeverity.Hotfix);
        var signed = CreateSignedManifest(manifest);
        var http = CreateHttp(signed);
        var checker = new CheckUpdate(
            "https://updates.example.test/latest.json",
            "1.0.0",
            http,
            new UpdateVerifier(signed.PublicKeyHex),
            Platform);

        var result = await checker.CheckAsync();

        Assert.Equal(UpdateCheckStatus.MandatoryUpdate, result.Status);
        Assert.NotNull(result.Manifest);
        Assert.Equal("2.0.0", result.Manifest!.Version);
    }

    [Theory]
    [InlineData(UpdateSeverity.Optional, UpdateCheckStatus.UpdateAvailable)]
    [InlineData(UpdateSeverity.Recommended, UpdateCheckStatus.UpdateAvailable)]
    [InlineData(UpdateSeverity.Required, UpdateCheckStatus.MandatoryUpdate)]
    [InlineData(UpdateSeverity.Hotfix, UpdateCheckStatus.MandatoryUpdate)]
    public async Task CheckAsync_MapsSeverityAndChannelIndependently(
        UpdateSeverity severity,
        UpdateCheckStatus expected)
    {
        var signed = CreateSignedManifest(CreateManifest(severity: severity));
        var checker = new CheckUpdate(
            "https://updates.example.test/latest-beta.json",
            "1.0.0",
            CreateHttp(signed),
            new UpdateVerifier(signed.PublicKeyHex),
            Platform);

        var result = await checker.CheckAsync();

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task CheckAsync_ReportsUpToDate()
    {
        var signed = CreateSignedManifest(CreateManifest(version: "1.0.0", severity: UpdateSeverity.Optional));
        var checker = new CheckUpdate(
            "https://updates.example.test/latest.json",
            "1.0.0",
            CreateHttp(signed),
            new UpdateVerifier(signed.PublicKeyHex),
            Platform);

        var result = await checker.CheckAsync();

        Assert.Equal(UpdateCheckStatus.UpToDate, result.Status);
        Assert.Null(result.Manifest);
    }

    [Fact]
    public async Task CheckAsync_ReportsMandatoryWhenMinimumVersionExceedsCurrent()
    {
        var signed = CreateSignedManifest(CreateManifest(version: "3.0.0", severity: UpdateSeverity.Optional, minimumAllowedVersion: "2.0.0"));
        var checker = new CheckUpdate(
            "https://updates.example.test/latest.json",
            "1.0.0",
            CreateHttp(signed),
            new UpdateVerifier(signed.PublicKeyHex),
            Platform);

        var result = await checker.CheckAsync();

        Assert.Equal(UpdateCheckStatus.MandatoryUpdate, result.Status);
    }

    [Fact]
    public async Task CheckAsync_RejectsBadSignature()
    {
        var manifest = CreateManifest();
        var signed = CreateSignedManifest(manifest);
        var http = CreateHttp((signed.PublicKeyHex, signed.Json, "AAAA"));
        var checker = new CheckUpdate(
            "https://updates.example.test/latest.json",
            "1.0.0",
            http,
            new UpdateVerifier(signed.PublicKeyHex),
            Platform);

        var result = await checker.CheckAsync();

        Assert.Equal(UpdateCheckStatus.Failed, result.Status);
        Assert.Contains("签名", result.Error);
    }

    [Fact]
    public async Task CheckAsync_RejectsWrongComponent()
    {
        var manifest = CreateManifest() with { Component = UpdateComponent.Zygote };
        var signed = CreateSignedManifest(manifest);
        var checker = new CheckUpdate(
            "https://updates.example.test/latest.json",
            "1.0.0",
            CreateHttp(signed),
            new UpdateVerifier(signed.PublicKeyHex),
            Platform);

        var result = await checker.CheckAsync();

        Assert.Equal(UpdateCheckStatus.Failed, result.Status);
    }

    [Fact]
    public async Task CheckAsync_RejectsIncompatiblePlatform()
    {
        // Keep the test independent from the OS hosting the test runner.
        // The manifest and verifier are evaluated against an explicit platform context.
        const string currentPlatform = "linux-x64";
        const string targetPlatform = "win-x64";
        var manifest = CreateManifest(targetPlatform: targetPlatform);
        var signed = CreateSignedManifest(manifest);
        var checker = new CheckUpdate(
            "https://updates.example.test/latest.json",
            "1.0.0",
            CreateHttp(signed),
            new UpdateVerifier(signed.PublicKeyHex),
            currentPlatform);

        var result = await checker.CheckAsync();

        Assert.Equal(UpdateCheckStatus.Failed, result.Status);
    }

    [Fact]
    public async Task CheckAsync_RejectsInvalidVersionAndDownloadUrl()
    {
        var manifest = CreateManifest(version: "bad");
        var signed = CreateSignedManifest(manifest);
        var checker = new CheckUpdate(
            "https://updates.example.test/latest.json",
            "1.0.0",
            CreateHttp(signed),
            new UpdateVerifier(signed.PublicKeyHex),
            Platform);
        Assert.Equal(UpdateCheckStatus.Failed, (await checker.CheckAsync()).Status);

        var nonHttps = CreateManifest(downloadUrl: "http://updates.example.test/a.zip");
        var signedNonHttps = CreateSignedManifest(nonHttps);
        var checkerNonHttps = new CheckUpdate(
            "https://updates.example.test/latest.json",
            "1.0.0",
            CreateHttp(signedNonHttps),
            new UpdateVerifier(signedNonHttps.PublicKeyHex),
            Platform);
        Assert.Equal(UpdateCheckStatus.Failed, (await checkerNonHttps.CheckAsync()).Status);
    }

    [Fact]
    public void ManifestUrl_MapsChannels()
    {
        Assert.Equal("https://starcloudfur.cn/downloads/latest.json", Starcloud.KernelCore.Update.consts.UpdateConst.ManifestUrl(Starcloud.KernelCore.Update.consts.ReleaseChannel.Release).AbsoluteUri);
        Assert.Equal("https://starcloudfur.cn/downloads/latest-beta.json", Starcloud.KernelCore.Update.consts.UpdateConst.ManifestUrl(Starcloud.KernelCore.Update.consts.ReleaseChannel.Beta).AbsoluteUri);
    }

    private static HttpClient CreateHttp((string PublicKeyHex, string Json, string Signature) signed)
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith(".sig", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(signed.Signature),
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(signed.Json),
            };
        });
        return new HttpClient(handler);
    }
}
