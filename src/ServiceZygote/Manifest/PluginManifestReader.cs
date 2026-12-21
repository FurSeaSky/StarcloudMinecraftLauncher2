using System.Text.Json;
using System.Text.RegularExpressions;
using Starcloud.Plugin.Abstractions.Discovery;
using Starcloud.Plugin.Abstractions.Manifest;

namespace ServiceZygote.Manifest;

public sealed partial class PluginManifestReader : IPluginManifestReader
{
    public const string ManifestFileName = "plugin.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public bool TryRead(string manifestPath, out PluginManifest? manifest, out string? error)
    {
        manifest = null;
        error = null;
        if (!File.Exists(manifestPath))
        {
            error = $"插件清单不存在：{manifestPath}";
            return false;
        }

        string json;
        try
        {
            json = File.ReadAllText(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"读取插件清单失败：{manifestPath}：{ex.Message}";
            return false;
        }

        ManifestDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<ManifestDocument>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            error = $"插件清单 JSON 解析失败：{manifestPath}：{ex.Message}";
            return false;
        }

        if (document is null)
        {
            error = $"插件清单为空：{manifestPath}";
            return false;
        }

        if (!TryMapRuntime(document.Runtime?.Type, out var runtimeType, out var runtimeError))
        {
            error = runtimeError;
            return false;
        }

        manifest = new PluginManifest
        {
            Id = document.Id ?? "",
            Name = document.Name ?? "",
            Version = document.Version ?? "",
            ApiVersion = string.IsNullOrWhiteSpace(document.ApiVersion) ? PluginApiVersion.Current : document.ApiVersion,
            Description = document.Description,
            RuntimeType = runtimeType,
            RuntimeEntry = document.Runtime?.Entry ?? "",
            RequiredDependencies = MapDependencies(document.Dependencies?.Required),
            OptionalDependencies = MapDependencies(document.Dependencies?.Optional),
            Permissions = document.Permissions ?? [],
        };
        return true;
    }

    private static IReadOnlyList<PluginDependency> MapDependencies(List<DependencyDocument>? dependencies)
    {
        if (dependencies is null || dependencies.Count == 0)
        {
            return [];
        }

        return dependencies
            .Select(d => new PluginDependency(d.Id ?? "", string.IsNullOrWhiteSpace(d.VersionRange) ? "*" : d.VersionRange))
            .ToArray();
    }

    private static bool TryMapRuntime(string? type, out PluginRuntimeType runtimeType, out string? error)
    {
        runtimeType = default;
        error = null;
        switch (type?.Trim().ToLowerInvariant())
        {
            case "dotnet":
                runtimeType = PluginRuntimeType.DotNet;
                return true;
            case "javascript":
                runtimeType = PluginRuntimeType.JavaScript;
                return true;
            case "python":
                runtimeType = PluginRuntimeType.Python;
                return true;
            case "frontend":
                runtimeType = PluginRuntimeType.Frontend;
                return true;
            default:
                error = $"插件清单的 runtime.type 非法：{type ?? "<缺失>"}";
                return false;
        }
    }

    private sealed class ManifestDocument
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Version { get; set; }
        public string? ApiVersion { get; set; }
        public string? Description { get; set; }
        public RuntimeDocument? Runtime { get; set; }
        public DependenciesDocument? Dependencies { get; set; }
        public string[]? Permissions { get; set; }
    }

    private sealed class RuntimeDocument
    {
        public string? Type { get; set; }
        public string? Entry { get; set; }
    }

    private sealed class DependenciesDocument
    {
        public List<DependencyDocument>? Required { get; set; }
        public List<DependencyDocument>? Optional { get; set; }
    }

    private sealed class DependencyDocument
    {
        public string? Id { get; set; }
        public string? VersionRange { get; set; }
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]*$")]
    internal static partial Regex IdPattern();
}
