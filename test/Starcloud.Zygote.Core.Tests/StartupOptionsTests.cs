using Starcloud.Ipc;
using Starcloud.Zygote.Bootstrap;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class StartupOptionsTests
{
    [Fact]
    public void LongDataRootFallsBackToTemporaryPluginEndpoint()
    {
        var dataRoot = Path.Combine(Path.GetTempPath(), new string('a', 120));
        var args = new[] { "--data-root", dataRoot, "--ipc-endpoint", "/tmp/starcloud-kernel.sock" };

        Assert.True(ZygoteStartupOptions.TryParse(args, out var options, out var error));
        Assert.Null(error);
        Assert.True(IpcSocketPath.FitsPlatformLimit(options!.PluginIpcEndpoint), options.PluginIpcEndpoint);
    }

    [Fact]
    public void NoLogFileFlagDisablesZygoteFileLogging()
    {
        var args = new[]
        {
            "--data-root", Path.GetTempPath(),
            "--ipc-endpoint", "/tmp/starcloud-kernel.sock",
            "--no-log-file",
        };

        Assert.True(ZygoteStartupOptions.TryParse(args, out var options, out var error));
        Assert.Null(error);
        Assert.False(options!.WriteLogFile);
    }

    [Fact]
    public void WriteLogFileIsEnabledByDefault()
    {
        var args = new[]
        {
            "--data-root", Path.GetTempPath(),
            "--ipc-endpoint", "/tmp/starcloud-kernel.sock",
        };

        Assert.True(ZygoteStartupOptions.TryParse(args, out var options, out _));
        Assert.True(options!.WriteLogFile);
    }

    [Fact]
    public void ExplicitTooLongPluginEndpointIsRejected()
    {
        var endpoint = "/" + new string('b', 120) + "/plugin.sock";
        var args = new[]
        {
            "--data-root", Path.GetTempPath(),
            "--ipc-endpoint", "/tmp/starcloud-kernel.sock",
            "--plugin-ipc-endpoint", endpoint,
        };

        Assert.False(ZygoteStartupOptions.TryParse(args, out _, out var error));
        Assert.Contains("过长", error);
    }
}
