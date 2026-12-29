namespace Starcloud.Zygote.dto;

public sealed record ZygoteOptions(
    IReadOnlyList<string> PluginDirectories,
    string DataRoot,
    string? PluginIpcEndpoint = null);
