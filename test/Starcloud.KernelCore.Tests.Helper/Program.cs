using Starcloud.Ipc;
using Starcloud.Ipc.consts;
using Starcloud.Zygote.Contracts;
using Starcloud.Zygote.Contracts.consts;

namespace Starcloud.KernelCore.Tests.Helper;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var mode = Environment.GetEnvironmentVariable("STARCLOUD_TEST_HELPER_MODE") ?? (args.Length > 0 ? args[0] : "never-ready");
        var endpoint = ReadOption(args, "--ipc-endpoint");

        switch (mode)
        {
            case "exit-before-ready":
                Console.WriteLine("stdout-before-ready");
                Console.Error.WriteLine("boom");
                return 3;
            case "callback-throws":
                for (var i = 0; i < 20_000; i++)
                {
                    Console.WriteLine($"stdout-line-{i:D5}");
                }
                Console.Error.WriteLine("callback-throws-completed");
                return 4;
            case "never-ready":
                await Task.Delay(Timeout.Infinite);
                return 0;
            case "smem-echo":
                return await RunSharedMemoryEchoAsync(args);
            case "ready":
            case "exits-after-ready":
            case "crash-after-ready":
            case "bad-handshake":
                break;
            default:
                await Task.Delay(Timeout.Infinite);
                return 0;
        }

        if (string.IsNullOrWhiteSpace(endpoint))
        {
            Console.Error.WriteLine("missing --ipc-endpoint");
            return 2;
        }

        await using var connection = await IpcSocketClient.ConnectAsync(endpoint, CancellationToken.None);
        var helloEnvelope = await connection.ReceiveAsync(CancellationToken.None)
            ?? throw new InvalidOperationException("kernel closed connection before hello");
        var hello = ZygoteControlProtocol.ReadHelloRequest(helloEnvelope);
        if (mode == "bad-handshake")
        {
            await connection.SendAsync(
                new IpcEnvelope(
                    IpcProtocol.Version,
                    ZygoteProcessProtocol.HelloResponseType,
                    helloEnvelope.CorrelationId,
                    ZygoteProcessProtocol.ZygoteSource,
                    ZygoteProcessProtocol.KernelSource,
                    Payload: "{\"protocolVersion\":999,\"processId\":1}"),
                CancellationToken.None);
            return 0;
        }

        await connection.SendAsync(
            ZygoteControlProtocol.CreateHelloResponse(
                Environment.ProcessId,
                "helper-data-root",
                helloEnvelope.CorrelationId),
            CancellationToken.None);

        return mode switch
        {
            "exits-after-ready" => await ExitAfterDelayAsync(0),
            "crash-after-ready" => await ExitAfterDelayAsync(7),
            "ready" => await WaitForShutdownAsync(connection),
            _ => 0,
        };
    }

    private static async Task<int> RunSharedMemoryEchoAsync(string[] args)
    {
        var path = ReadOption(args, "--smem-path");
        if (string.IsNullOrWhiteSpace(path))
        {
            Console.Error.WriteLine("missing --smem-path");
            return 2;
        }

        await using var connection = await SharedMemoryIpcConnection.ConnectAsync(path, cancellationToken: CancellationToken.None);
        while (true)
        {
            var envelope = await connection.ReceiveAsync(CancellationToken.None);
            if (envelope is null)
            {
                return 0;
            }

            await connection.SendAsync(
                new IpcEnvelope(
                    envelope.ProtocolVersion,
                    envelope.Type,
                    envelope.CorrelationId,
                    "helper",
                    envelope.Source,
                    envelope.Payload),
                CancellationToken.None);
            if (string.Equals(envelope.Type, "stop", StringComparison.Ordinal))
            {
                return 0;
            }
        }
    }

    private static async Task<int> ExitAfterDelayAsync(int exitCode)
    {
        await Task.Delay(100);
        return exitCode;
    }

    private static async Task<int> WaitForShutdownAsync(IpcSocketConnection connection)
    {
        while (true)
        {
            var envelope = await connection.ReceiveAsync(CancellationToken.None);
            if (envelope is null)
            {
                await Task.Delay(Timeout.Infinite);
                return 0;
            }

            if (string.Equals(envelope.Type, ZygoteProcessProtocol.ShutdownRequestType, StringComparison.Ordinal))
            {
                await connection.SendAsync(
                    ZygoteControlProtocol.CreateShutdownResponse(true, null, envelope.CorrelationId),
                    CancellationToken.None);
                return 0;
            }
        }
    }

    private static string? ReadOption(string[] args, string option)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], option, StringComparison.Ordinal))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}
