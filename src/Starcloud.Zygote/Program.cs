using Starcloud.Ipc;
using Starcloud.Ipc.exception;
using Starcloud.Zygote.Contracts.dto;
using Starcloud.Logger.dto;
using Starcloud.Logger.@enum;
using Starcloud.Plugin.Abstractions.Ipc;
using Starcloud.Zygote.Bootstrap;
using Starcloud.Zygote.Contracts;
using Starcloud.Zygote.Contracts.consts;
using Starcloud.Zygote.Ipc;
using Starcloud.Zygote.Logging;
using Starcloud.Zygote.Logging.Intf;
using ZygoteOptions = Starcloud.Zygote.dto.ZygoteOptions;

namespace Starcloud.Zygote;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (!ZygoteStartupOptions.TryParse(args, out var options, out var parseError))
        {
            Console.Error.WriteLine($"[Zygote] 参数错误：{parseError}");
            return ZygoteExitCodes.InvalidArguments;
        }

        var startup = options!;
        Starcloud.Logger.Logger.Instance.Configure(new LoggerOptions
        {
            WriteToConsole = true,
            WriteToFile = startup.WriteLogFile,
            MinimumLevel = LogLevel.Debug,
            LogDirectory = Path.Combine(startup.DataRoot, "logs"),
        });
        var logger = ZygoteLogger.Create(Starcloud.Logger.Logger.Instance, "Zygote");

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            logger.Warn("收到终止信号，准备停止 Zygote。");
            cts.Cancel();
        };

        logger.Info($"Zygote 启动：PID={Environment.ProcessId}，版本={ZygoteProcessProtocol.Version}。");
        logger.Debug($"数据目录：{startup.DataRoot}");
        logger.Debug($"Kernel IPC 端点：{startup.KernelIpcEndpoint}");
        logger.Debug($"插件 IPC 端点：{startup.PluginIpcEndpoint}");

        IpcSocketConnection? kernelConnection = null;
        ZygoteHost? host = null;
        PluginIpcServer? pluginServer = null;
        var exitCode = ZygoteExitCodes.Success;

        try
        {
            kernelConnection = await IpcSocketClient.ConnectAsync(startup.KernelIpcEndpoint, cts.Token)
                .ConfigureAwait(false);
            logger.Debug("已连接 Kernel IPC 端点。");

            var helloEnvelope = await kernelConnection.ReceiveAsync(cts.Token).ConfigureAwait(false);
            if (helloEnvelope is null)
            {
                logger.Error("Kernel 在发送握手请求前关闭了 IPC 连接。");
                return ZygoteExitCodes.IpcHandshakeFailed;
            }

            ZygoteHelloPayload hello;
            try
            {
                hello = ZygoteControlProtocol.ReadHelloRequest(helloEnvelope);
            }
            catch (IpcException ex)
            {
                logger.Error($"读取 Kernel 握手请求失败：{ex.Message}", ex);
                return ZygoteExitCodes.IpcHandshakeFailed;
            }

            logger.Info($"收到 Kernel 握手请求：Kernel PID={hello.ProcessId}。");
            await kernelConnection.SendAsync(
                ZygoteControlProtocol.CreateHelloResponse(
                    Environment.ProcessId,
                    startup.DataRoot,
                    helloEnvelope.CorrelationId),
                cts.Token).ConfigureAwait(false);
            logger.Info("Zygote IPC 握手完成，已向 Kernel 报告就绪。");

            var pluginDirectories = new[]
            {
                Path.Combine(startup.DataRoot, "plugins"),
            };
            host = new ZygoteHost(
                logger,
                new ZygoteOptions(pluginDirectories, startup.DataRoot, startup.PluginIpcEndpoint));
            host.Initialize();

            pluginServer = new PluginIpcServer(startup.PluginIpcEndpoint, host.Hub, logger);
            pluginServer.Start();
            Environment.SetEnvironmentVariable(
                PluginIpcProtocol.EndpointEnvironmentVariable,
                pluginServer.EndpointPath);
            Environment.SetEnvironmentVariable(
                PluginIpcProtocol.AuthTokenEnvironmentVariable,
                host.Hub.AuthToken);
            Environment.SetEnvironmentVariable(
                PluginIpcProtocol.TransportEnvironmentVariable,
                PluginIpcProtocol.TransportSocket);
            logger.Info($"插件 IPC 端点是 {pluginServer.EndpointPath}，认证令牌已配置。");

            await host.StartAsync(cts.Token).ConfigureAwait(false);

            exitCode = await WaitForShutdownAsync(
                kernelConnection,
                host,
                logger,
                cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            logger.Info("Zygote 收到取消请求，开始停止。");
        }
        catch (IpcException ex)
        {
            logger.Error($"Zygote IPC 通信失败：{ex.Message}", ex);
            exitCode = ZygoteExitCodes.IpcHandshakeFailed;
        }
        catch (Exception ex)
        {
            logger.Error("Zygote 运行失败。", ex);
            exitCode = ZygoteExitCodes.StartupFailed;
        }
        finally
        {
            try
            {
                if (host is not null)
                {
                    await host.StopAllAsync(CancellationToken.None).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                logger.Error("停止插件时出错。", ex);
            }

            if (pluginServer is not null)
            {
                await pluginServer.DisposeAsync().ConfigureAwait(false);
            }

            if (host is not null)
            {
                await host.DisposeAsync().ConfigureAwait(false);
            }

            if (kernelConnection is not null)
            {
                await kernelConnection.DisposeAsync().ConfigureAwait(false);
            }
        }

        logger.Info($"Zygote 退出：退出码 {exitCode}。");
        await Starcloud.Logger.Logger.Instance.FlushAsync().ConfigureAwait(false);
        return exitCode;
    }

    private static async Task<int> WaitForShutdownAsync(
        IpcSocketConnection kernelConnection,
        ZygoteHost host,
        IZygoteLogger logger,
        CancellationToken cancellationToken)
    {
        logger.Info("Zygote 进入运行状态，等待 Kernel 指令。");
        while (!cancellationToken.IsCancellationRequested)
        {
            IpcEnvelope? envelope;
            try
            {
                envelope = await kernelConnection.ReceiveAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (IpcConnectionClosedException ex)
            {
                logger.Warn($"Kernel IPC 连接已关闭：{ex.Message}");
                return ZygoteExitCodes.Success;
            }

            if (envelope is null)
            {
                logger.Info("Kernel 关闭了 IPC 连接，Zygote 退出。");
                return ZygoteExitCodes.Success;
            }

            if (string.Equals(
                    envelope.Type,
                    ZygoteProcessProtocol.ShutdownRequestType,
                    StringComparison.Ordinal))
            {
                logger.Info($"收到 Kernel 关闭请求：CorrelationId={envelope.CorrelationId}。");
                string? shutdownError = null;
                try
                {
                    await host.StopAllAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    shutdownError = ex.Message;
                    logger.Error("处理关闭请求时停止插件失败。", ex);
                }

                await kernelConnection.SendAsync(
                    ZygoteControlProtocol.CreateShutdownResponse(
                        shutdownError is null,
                        shutdownError,
                        envelope.CorrelationId),
                    CancellationToken.None).ConfigureAwait(false);
                logger.Info("已响应 Kernel 关闭请求。");
                return shutdownError is null ? ZygoteExitCodes.Success : ZygoteExitCodes.StartupFailed;
            }

            logger.Warn($"收到未知 Kernel IPC 消息：{envelope.Type}（CorrelationId={envelope.CorrelationId}）。");
        }

        return ZygoteExitCodes.Success;
    }
}
