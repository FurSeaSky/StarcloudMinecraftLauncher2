using System.Diagnostics;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.BasePlugin;
using Starcloud.Plugin.TestPlugin;
using Starcloud.Zygote.Bootstrap;
using Starcloud.Zygote.Communication;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.enums;
using Starcloud.Zygote.Lifecycle;
using Xunit;

namespace Starcloud.Zygote.Core.Tests;

public sealed class LifecycleTests
{
    [Fact]
    public async Task StartAsync_LoadsBasePluginRegistersServiceAndStopsInReverse()
    {
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = Path.Combine(root, "plugins", "helper");
        Directory.CreateDirectory(pluginDir);
        var helperDll = Path.Combine(AppContext.BaseDirectory, "Starcloud.Zygote.Core.Tests.HelperPlugin.dll");
        Assert.True(File.Exists(helperDll), $"helper plugin missing: {helperDll}");
        File.Copy(helperDll, Path.Combine(pluginDir, "Starcloud.Zygote.Core.Tests.HelperPlugin.dll"));
        File.WriteAllText(Path.Combine(pluginDir, "plugin.json"), """
        {
          "id": "helper-plugin",
          "name": "Helper",
          "version": "1.0.0",
          "runtime": { "type": "dotnet", "entry": "Starcloud.Zygote.Core.Tests.HelperPlugin.dll" }
        }
        """);

        var logger = new ZygoteTestLogger();
        await using var host = new ZygoteHost(logger, new ZygoteOptions(new[] { Path.Combine(root, "plugins") }, root));
        host.Initialize();
        await host.StartAsync();

        Assert.Single(host.Statuses);
        Assert.Equal(PluginState.Started, host.Statuses[0].State);
        Assert.Contains("helper-plugin", host.Report);

        var call = await host.Hub.CallAsync("tester", "helper.greeting", "greet", "world", CancellationToken.None);
        Assert.True(call.Success);
        Assert.Equal("world", call.Result);

        await host.StopAllAsync();
        Assert.Contains(logger.Entries, e => e.Message.Contains("插件已停止：helper-plugin"));
    }

    [Fact]
    public async Task StartAsync_LoadsConcreteTestPluginAndExercisesLifecycleAndCommunication()
    {
        Assert.True(typeof(BasePlugin).IsAbstract);
        Assert.False(typeof(TestPlugin).IsAbstract);

        var root = ManifestAndDiscoveryTests.CreateTempDir();
        var pluginDir = Path.Combine(root, "plugins", "test-plugin");
        Directory.CreateDirectory(pluginDir);

        var pluginAssembly = Path.Combine(AppContext.BaseDirectory, "Starcloud.Plugin.TestPlugin.dll");
        Assert.True(File.Exists(pluginAssembly), $"test plugin assembly missing: {pluginAssembly}");
        File.Copy(pluginAssembly, Path.Combine(pluginDir, "Starcloud.Plugin.TestPlugin.dll"));
        var basePluginAssembly = Path.Combine(AppContext.BaseDirectory, "Starcloud.Plugin.BasePlugin.dll");
        Assert.True(File.Exists(basePluginAssembly), $"base plugin assembly missing: {basePluginAssembly}");
        File.Copy(basePluginAssembly, Path.Combine(pluginDir, "Starcloud.Plugin.BasePlugin.dll"));
        File.Copy(
            Path.Combine(AppContext.BaseDirectory, "TestPlugin.plugin.json"),
            Path.Combine(pluginDir, "plugin.json"));

        var logger = new ZygoteTestLogger();
        await using var host = new ZygoteHost(logger, new ZygoteOptions(new[] { Path.Combine(root, "plugins") }, root));
        host.Initialize();
        await host.StartAsync();

        var status = Assert.Single(host.Statuses);
        Assert.Equal(PluginState.Started, status.State);
        Assert.Contains("starcloud.test-plugin", host.Report);
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("TestPlugin 初始化"));
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("TestPlugin 启动"));

        var call = await host.Hub.CallAsync(
            "test-runner",
            "starcloud.test-plugin",
            "echo",
            "zygote-ok",
            CancellationToken.None);
        Assert.True(call.Success);
        Assert.Equal("zygote-ok", call.Result);

        await host.StopAllAsync();
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("TestPlugin 停止"));
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("插件已停止：starcloud.test-plugin"));
    }

    [Fact]
    public async Task PublishOutput_CanBeDeployedLoadedStartedAndCalledThroughCommunicationHub()
    {
        var repositoryRoot = FindRepositoryRoot();
        var projectPath = Path.Combine(repositoryRoot, "src", "Starcloud.Plugin.TestPlugin", "Starcloud.Plugin.TestPlugin.csproj");
        Assert.True(File.Exists(projectPath), $"plugin project missing: {projectPath}");
        var root = ManifestAndDiscoveryTests.CreateTempDir();
        try
        {
            var publishDirectory = Path.Combine(root, "publish");
            var publish = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    WorkingDirectory = repositoryRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                }
            };
            publish.StartInfo.ArgumentList.Add("publish");
            publish.StartInfo.ArgumentList.Add(projectPath);
            publish.StartInfo.ArgumentList.Add("--configuration");
            publish.StartInfo.ArgumentList.Add("Release");
            publish.StartInfo.ArgumentList.Add("--output");
            publish.StartInfo.ArgumentList.Add(publishDirectory);
            publish.StartInfo.ArgumentList.Add("--nologo");
            publish.StartInfo.ArgumentList.Add("--verbosity");
            publish.StartInfo.ArgumentList.Add("quiet");
            // This test runs inside dotnet test. Disable MSBuild build servers and
            // node reuse so the nested publish cannot contend with the outer test build.
            publish.StartInfo.ArgumentList.Add("--disable-build-servers");
            publish.StartInfo.ArgumentList.Add("--no-restore");
            publish.StartInfo.ArgumentList.Add("-m:1");
            publish.StartInfo.ArgumentList.Add("-nodeReuse:false");
            Assert.True(publish.Start(), "failed to start dotnet publish");
            var stdoutTask = publish.StandardOutput.ReadToEndAsync();
            var stderrTask = publish.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            try
            {
                await publish.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                try
                {
                    publish.Kill(entireProcessTree: true);
                    await publish.WaitForExitAsync();
                }
                catch (InvalidOperationException)
                {
                    // The process exited between the timeout and Kill.
                }

                throw new TimeoutException(
                    "dotnet publish exceeded the 3-minute integration-test timeout.");
            }

            var stdout = await stdoutTask;
            var stderr = await stderrTask;
            Assert.True(publish.ExitCode == 0,
                $"dotnet publish failed ({publish.ExitCode}). stdout: {stdout} stderr: {stderr}");

            Assert.True(File.Exists(Path.Combine(publishDirectory, "Starcloud.Plugin.TestPlugin.dll")));
            Assert.True(File.Exists(Path.Combine(publishDirectory, "Starcloud.Plugin.BasePlugin.dll")));
            Assert.True(File.Exists(Path.Combine(publishDirectory, "plugin.json")));
            var pluginRoot = Path.Combine(root, "plugins");
            var deployedPlugin = Path.Combine(pluginRoot, "starcloud.test-plugin");
            Directory.CreateDirectory(deployedPlugin);
            foreach (var file in Directory.EnumerateFiles(publishDirectory))
                File.Copy(file, Path.Combine(deployedPlugin, Path.GetFileName(file)));

            var logger = new ZygoteTestLogger();
            await using var host = new ZygoteHost(
                logger, new ZygoteOptions(new[] { pluginRoot }, Path.Combine(root, "data")));
            host.Initialize();
            Assert.Empty(host.InvalidPlugins);
            Assert.Single(host.Plan.Order);
            await host.StartAsync();
            var status = Assert.Single(host.Statuses);
            Assert.Equal(PluginState.Started, status.State);
            var echo = await host.Hub.CallAsync(
                "publish-integration-test", "starcloud.test-plugin", "echo",
                "published-plugin-ok", CancellationToken.None);
            Assert.True(echo.Success);
            Assert.Equal("published-plugin-ok", echo.Result);
            await host.StopAllAsync();
            Assert.Contains(logger.Entries, entry => entry.Message.Contains("TestPlugin 停止"));
        }
        finally
        {
            await DeleteDirectoryAfterPluginUnloadAsync(root);
        }
    }

    private static async Task DeleteDirectoryAfterPluginUnloadAsync(string path)
    {
        // Collectible AssemblyLoadContext unload is asynchronous. On Windows,
        // loaded plugin files remain locked until the context is collected.
        for (var attempt = 0; attempt < 10; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (Exception ex) when (
                attempt < 9 && (ex is IOException or UnauthorizedAccessException))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100));
            }
        }

        Directory.Delete(path, recursive: true);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Starcloud-Minecraft-Launcher.slnx")))
                return directory.FullName;
        }
        throw new DirectoryNotFoundException($"Could not locate repository root from {AppContext.BaseDirectory}");
    }

}
