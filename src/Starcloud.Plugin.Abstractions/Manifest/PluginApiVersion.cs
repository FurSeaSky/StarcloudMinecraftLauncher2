namespace Starcloud.Plugin.Abstractions.Manifest;

public static class PluginApiVersion
{
    public const string Current = "1";

    public static IReadOnlyList<string> Supported { get; } = new[] { Current };

    public static bool IsSupported(string? apiVersion) =>
        !string.IsNullOrWhiteSpace(apiVersion) &&
        Supported.Contains(apiVersion.Trim(), StringComparer.Ordinal);
}
