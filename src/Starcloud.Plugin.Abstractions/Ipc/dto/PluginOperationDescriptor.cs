namespace Starcloud.Plugin.Abstractions.Ipc.dto;

public sealed record PluginOperationDescriptor(string Contract, string Operation, bool Idempotent = false);
