using System.Text.Json;
using System.Text.RegularExpressions;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Zygote.dto;

namespace Starcloud.Zygote.Manifest;

public static partial class ZygoteManifestReader
{
    public const string ManifestFileName = "plugin.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static PluginManifestReadResult Read(string manifestPath)
    {
        if (!File.Exists(manifestPath))
        {
            return new PluginManifestReadResult(null, new[] { $"插件清单不存在：{manifestPath}" });
        }

        string json;
        try
        {
            json = File.ReadAllText(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new PluginManifestReadResult(null, new[] { $"读取插件清单失败：{manifestPath}：{ex.Message}" });
        }

        ManifestDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<ManifestDocument>(json, SerializerOptions);
        }
        catch (JsonException ex)
        {
            return new PluginManifestReadResult(null, new[] { $"插件清单 JSON 无效：{ex.Message}" });
        }

        if (document is null)
        {
            return new PluginManifestReadResult(null, new[] { "插件清单为空。" });
        }

        var errors = new List<string>();
        var runtimeType = ParseRuntimeType(document.Runtime?.Type, errors);
        var manifest = new PluginManifest
        {
            Id = document.Id?.Trim() ?? string.Empty,
            Name = document.Name?.Trim() ?? string.Empty,
            Version = document.Version?.Trim() ?? string.Empty,
            ApiVersion = string.IsNullOrWhiteSpace(document.ApiVersion)
                ? PluginApiVersion.Current
                : document.ApiVersion.Trim(),
            Description = document.Description,
            RuntimeType = runtimeType,
            RuntimeEntry = document.Runtime?.Entry?.Trim() ?? string.Empty,
            RequiredDependencies = ReadDependencies(document.Dependencies?.Required),
            OptionalDependencies = ReadDependencies(document.Dependencies?.Optional),
            Permissions = document.Permissions?.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToArray()
                ?? Array.Empty<string>(),
        };

        errors.AddRange(ZygoteManifestValidator.Validate(manifest).Select(i => $"{i.Field}: {i.Message}"));
        return errors.Count == 0
            ? new PluginManifestReadResult(manifest, Array.Empty<string>())
            : new PluginManifestReadResult(manifest, errors);
    }

    private static PluginRuntimeType ParseRuntimeType(string? type, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            errors.Add("runtime.type 不能为空。");
            return PluginRuntimeType.DotNet;
        }

        return type.Trim().ToLowerInvariant() switch
        {
            "dotnet" => PluginRuntimeType.DotNet,
            "javascript" or "js" => PluginRuntimeType.JavaScript,
            "python" or "py" => PluginRuntimeType.Python,
            "frontend" => PluginRuntimeType.Frontend,
            _ => UnknownRuntimeType(type, errors),
        };
    }

    private static PluginRuntimeType UnknownRuntimeType(string type, List<string> errors)
    {
        errors.Add($"插件清单的 runtime.type 非法：{type}");
        return PluginRuntimeType.DotNet;
    }

    private static IReadOnlyList<PluginDependency> ReadDependencies(IReadOnlyList<DependencyDocument>? documents)
    {
        if (documents is null)
        {
            return Array.Empty<PluginDependency>();
        }

        return documents
            .Select(d => new PluginDependency(
                d?.Id?.Trim() ?? string.Empty,
                string.IsNullOrWhiteSpace(d?.VersionRange) ? "*" : d!.VersionRange.Trim()))
            .ToArray();
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]*$")]
    private static partial Regex IdPattern();

    private sealed class ManifestDocument
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Version { get; set; }

        public string? ApiVersion { get; set; }

        public string? Description { get; set; }

        public RuntimeDocument? Runtime { get; set; }

        public DependenciesDocument? Dependencies { get; set; }

        public List<string>? Permissions { get; set; }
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
}
