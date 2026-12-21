using Starcloud.Plugin.Abstractions.Manifest;

namespace ServiceZygote.Manifest;

public sealed class ManifestValidator : IManifestValidator
{
    public IReadOnlyList<PluginManifestIssue> Validate(PluginManifest manifest)
    {
        var issues = new List<PluginManifestIssue>();
        if (manifest is null)
        {
            issues.Add(new PluginManifestIssue("", "插件清单为空"));
            return issues;
        }

        if (string.IsNullOrWhiteSpace(manifest.Id) || !PluginManifestReader.IdPattern().IsMatch(manifest.Id))
        {
            issues.Add(new PluginManifestIssue("id", $"插件 id 非法：{manifest.Id ?? "<缺失>"}（只允许小写字母、数字、点、下划线和连字符）"));
        }
        if (string.IsNullOrWhiteSpace(manifest.Name))
        {
            issues.Add(new PluginManifestIssue("name", "插件 name 不能为空"));
        }
        if (!VersionRange.TryParse(manifest.Version, out _))
        {
            issues.Add(new PluginManifestIssue("version", $"插件 version 非法：{manifest.Version ?? "<缺失>"}"));
        }
        if (string.IsNullOrWhiteSpace(manifest.ApiVersion) || !PluginApiVersion.Supported.Contains(manifest.ApiVersion))
        {
            issues.Add(new PluginManifestIssue("apiVersion", $"插件 apiVersion 不受支持：{manifest.ApiVersion ?? "<缺失>"}（支持：{string.Join("/", PluginApiVersion.Supported)}）"));
        }
        if (string.IsNullOrWhiteSpace(manifest.RuntimeEntry))
        {
            issues.Add(new PluginManifestIssue("runtime.entry", "runtime.entry 不能为空"));
        }

        ValidateDependencies(manifest.RequiredDependencies, "dependencies.required", required: true, manifest.Id, issues);
        ValidateDependencies(manifest.OptionalDependencies, "dependencies.optional", required: false, manifest.Id, issues);
        return issues;
    }

    private static void ValidateDependencies(
        IReadOnlyList<PluginDependency>? dependencies,
        string field,
        bool required,
        string? pluginId,
        List<PluginManifestIssue> issues)
    {
        if (dependencies is null)
        {
            if (required)
            {
                issues.Add(new PluginManifestIssue(field, $"{field} 不能为 null"));
            }
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dependency in dependencies)
        {
            if (dependency is null || string.IsNullOrWhiteSpace(dependency.Id))
            {
                issues.Add(new PluginManifestIssue(field, $"{field} 中存在缺少 id 的依赖"));
                continue;
            }
            if (string.Equals(dependency.Id, pluginId, StringComparison.Ordinal))
            {
                issues.Add(new PluginManifestIssue(field, $"插件 {pluginId} 不能依赖自身"));
            }
            if (!seen.Add(dependency.Id))
            {
                issues.Add(new PluginManifestIssue(field, $"{field} 中依赖 {dependency.Id} 重复"));
            }
            if (!VersionRange.IsValid(dependency.VersionRange))
            {
                issues.Add(new PluginManifestIssue(field, $"依赖 {dependency.Id} 的版本范围非法：{dependency.VersionRange}"));
            }
        }
    }
}
