using Starcloud.Ipc;
using Starcloud.Zygote.Core.Tests;
using Starcloud.Zygote.Discovery;
using Starcloud.Zygote.Manifest;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class ManifestAndDiscoveryTests
{
    [Fact]
    public void Reader_ParsesValidManifest()
    {
        var dir = CreateTempDir();
        var path = Path.Combine(dir, "plugin.json");
        File.WriteAllText(path, """
        {
          "id": "sample-plugin",
          "name": "Sample",
          "version": "1.2.3",
          "runtime": { "type": "dotnet", "entry": "Sample.dll" },
          "dependencies": {
            "required": [ { "id": "base", "versionRange": ">=1.0.0" } ],
            "optional": [ { "id": "extra" } ]
          },
          "permissions": [ "read-data" ]
        }
        """);

        var result = ZygoteManifestReader.Read(path);

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Manifest);
        Assert.Equal("sample-plugin", result.Manifest!.Id);
        Assert.Equal("1.2.3", result.Manifest.Version);
        Assert.Equal("Sample.dll", result.Manifest.RuntimeEntry);
        Assert.Single(result.Manifest.RequiredDependencies);
        Assert.Single(result.Manifest.OptionalDependencies);
        Assert.Equal(new[] { "read-data" }, result.Manifest.Permissions);
    }

    [Fact]
    public void Reader_ReportsInvalidRuntimeTypeAndMissingFields()
    {
        var dir = CreateTempDir();
        var path = Path.Combine(dir, "plugin.json");
        File.WriteAllText(path, """{ "id": "Bad Id", "name": "", "version": "abc", "runtime": { "type": "lua", "entry": "" } }""");

        var result = ZygoteManifestReader.Read(path);

        Assert.NotNull(result.Manifest);
        Assert.Contains(result.Errors, e => e.Contains("runtime.type"));
        Assert.Contains(result.Errors, e => e.Contains("id"));
        Assert.Contains(result.Errors, e => e.Contains("version"));
        Assert.Contains(result.Errors, e => e.Contains("runtime.entry"));
    }

    [Fact]
    public void Discovery_ScansSubdirectoriesWithManifest()
    {
        var root = CreateTempDir();
        var a = Path.Combine(root, "plugin-a");
        var b = Path.Combine(root, "no-manifest");
        Directory.CreateDirectory(a);
        Directory.CreateDirectory(b);
        File.WriteAllText(Path.Combine(a, "plugin.json"), """
        { "id": "plugin-a", "name": "A", "version": "1.0.0", "runtime": { "type": "dotnet", "entry": "A.dll" } }
        """);

        var logger = new ZygoteTestLogger();
        var discovered = new PluginDiscovery(logger).Discover(new[] { root });

        Assert.Single(discovered);
        Assert.Equal("plugin-a", discovered[0].Manifest!.Id);
        Assert.Null(discovered[0].Error);
    }

    internal static string CreateTempDir()
    {
        // Derive test roots from the same portable short-path policy as IPC endpoints.
        // This avoids macOS TMPDIR paths exceeding sockaddr_un limits and avoids /tmp symlinks.
        var socketPath = IpcSocketPath.CreateTemporary("sc-test");
        var path = Path.ChangeExtension(socketPath, ".dir");
        Directory.CreateDirectory(path);
        return path;
    }
}
