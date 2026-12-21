using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Starcloud.Kernel.KernelConsts;
using Starcloud.Kernel.KernelFeatures;
using Starcloud.Kernel.KernelFeatures.KernelUpdate;
using Xunit;

namespace Starcloud.Kernel.Tests;

public class UpdatePipelineTests
{
    [Fact]
    public async Task Installer_DownloadsVerifiesAndStagesZip()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-stage-" + Guid.NewGuid().ToString("N"));
        var payload = CreateZipBytes(("zygote/Zygote.dll", "dummy"));
        var hash = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        var manifest = new UpdateManifest
        {
            Version = "2.0.0",
            Notes = "major",
            Portable = new UpdateArtifact { File = "kernel-2.0.0.zip", Sha256 = hash, Size = payload.Length },
        };
        var manifestUri = new Uri("https://starcloudfur.cn/downloads/latest.json");
        var check = new UpdateCheckResult(manifest, manifestUri, false, "1.0.0", true);
        var handler = new StubHandler(req =>
        {
            Assert.Equal(new Uri("https://starcloudfur.cn/downloads/kernel-2.0.0.zip"), req.RequestUri);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) };
        });
        try
        {
            var store = new PendingUpdateStore(root);
            var installer = new KernelUpdateInstaller(new HttpClient(handler), store);
            var staged = await installer.DownloadAndStageAsync(check);
            Assert.Equal("2.0.0", staged.Version);
            Assert.Equal(hash, staged.Sha256);
            Assert.True(File.Exists(Path.Combine(staged.StagingDirectory, "zygote", "Zygote.dll")));
            var pending = store.ReadPending();
            Assert.NotNull(pending);
            Assert.Equal("2.0.0", pending!.Version);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Installer_RejectsHashMismatch()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-stage-" + Guid.NewGuid().ToString("N"));
        var payload = CreateZipBytes(("a.txt", "x"));
        var manifest = new UpdateManifest
        {
            Version = "2.0.0",
            Portable = new UpdateArtifact { File = "p.zip", Sha256 = new string('a', 64), Size = payload.Length },
        };
        var check = new UpdateCheckResult(manifest, new Uri("https://starcloudfur.cn/downloads/latest.json"), false, "1.0.0", true);
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) });
        try
        {
            var installer = new KernelUpdateInstaller(new HttpClient(handler), new PendingUpdateStore(root));
            await Assert.ThrowsAsync<InvalidDataException>(() => installer.DownloadAndStageAsync(check));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Installer_RejectsNonHttpsArtifact()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-stage-" + Guid.NewGuid().ToString("N"));
        var manifest = new UpdateManifest
        {
            Version = "2.0.0",
            Portable = new UpdateArtifact { File = "p.zip", Sha256 = new string('a', 64), Size = 10 },
        };
        var check = new UpdateCheckResult(manifest, new Uri("http://insecure.test/latest.json"), false, "1.0.0", true);
        var installer = new KernelUpdateInstaller(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))), new PendingUpdateStore(root));
        await Assert.ThrowsAsync<InvalidOperationException>(() => installer.DownloadAndStageAsync(check));
    }

    [Fact]
    public async Task ActivationCoordinator_ActivatesPendingAndClears()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-activate-" + Guid.NewGuid().ToString("N"));
        var staging = Path.Combine(root, "staging", "content");
        var current = Path.Combine(root, "current");
        var backup = Path.Combine(root, "backup");
        Directory.CreateDirectory(staging);
        Directory.CreateDirectory(current);
        File.WriteAllText(Path.Combine(staging, "new.txt"), "new");
        File.WriteAllText(Path.Combine(current, "old.txt"), "old");
        try
        {
            var store = new PendingUpdateStore(root);
            store.WritePending(new PendingUpdate("2.0.0", staging, DateTimeOffset.UtcNow));
            var coordinator = new UpdateActivationCoordinator(store, current, backup);
            var result = await coordinator.ApplyOnStartupAsync();
            Assert.Equal(UpdateActivationOutcome.Activated, result.Outcome);
            Assert.True(File.Exists(Path.Combine(current, "new.txt")));
            Assert.True(File.Exists(Path.Combine(backup, "old.txt")));
            Assert.Null(store.ReadPending());
            var again = await coordinator.ApplyOnStartupAsync();
            Assert.Equal(UpdateActivationOutcome.NoPendingUpdate, again.Outcome);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ActivationCoordinator_RollsBackWhenStagingMissing()
    {
        var root = Path.Combine(Path.GetTempPath(), "starcloud-activate-" + Guid.NewGuid().ToString("N"));
        var current = Path.Combine(root, "current");
        var backup = Path.Combine(root, "backup");
        Directory.CreateDirectory(current);
        File.WriteAllText(Path.Combine(current, "old.txt"), "old");
        try
        {
            var store = new PendingUpdateStore(root);
            store.WritePending(new PendingUpdate("2.0.0", Path.Combine(root, "missing"), DateTimeOffset.UtcNow));
            var coordinator = new UpdateActivationCoordinator(store, current, backup);
            var result = await coordinator.ApplyOnStartupAsync();
            Assert.Equal(UpdateActivationOutcome.RolledBack, result.Outcome);
            Assert.True(File.Exists(Path.Combine(current, "old.txt")));
            Assert.Null(store.ReadPending());
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static byte[] CreateZipBytes(params (string Path, string Content)[] entries)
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

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
