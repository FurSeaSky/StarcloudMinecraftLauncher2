using Starcloud.Zygote.dto;

namespace Starcloud.Zygote.Manifest;

public static class ZygoteManifestValidator
{
    public static IReadOnlyList<PluginManifestIssue> Validate(Starcloud.Plugin.Abstractions.Manifest.PluginManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        var issues = new List<PluginManifestIssue>();

        if (string.IsNullOrWhiteSpace(manifest.Id))
        {
            issues.Add(new PluginManifestIssue("id", "插件 id 不能为空。"));
        }
        else if (manifest.Id.Length > 128 || !IsValidId(manifest.Id))
        {
            issues.Add(new PluginManifestIssue(
                "id",
                $"插件 id 非法：{manifest.Id}（只允许小写字母、数字、点、下划线和连字符，且长度不超过 128）。"));
        }

        if (string.IsNullOrWhiteSpace(manifest.Name))
        {
            issues.Add(new PluginManifestIssue("name", "插件 name 不能为空。"));
        }

        if (!VersionRangeSpec.TryParseVersion(manifest.Version, out _))
        {
            issues.Add(new PluginManifestIssue("version", $"插件 version 非法：{manifest.Version}。"));
        }

        if (!Starcloud.Plugin.Abstractions.Manifest.PluginApiVersion.IsSupported(manifest.ApiVersion))
        {
            issues.Add(new PluginManifestIssue(
                "apiVersion",
                $"插件 apiVersion 不受支持：{manifest.ApiVersion}（支持：{string.Join(", ", Starcloud.Plugin.Abstractions.Manifest.PluginApiVersion.Supported)}）。"));
        }

        if (string.IsNullOrWhiteSpace(manifest.RuntimeEntry))
        {
            issues.Add(new PluginManifestIssue("runtime.entry", "插件 runtime.entry 不能为空。"));
        }

        ValidateDependencies(manifest, manifest.RequiredDependencies, "required", issues);
        ValidateDependencies(manifest, manifest.OptionalDependencies, "optional", issues);

        return issues;
    }

    private static void ValidateDependencies(
        Starcloud.Plugin.Abstractions.Manifest.PluginManifest manifest,
        IReadOnlyList<Starcloud.Plugin.Abstractions.Manifest.PluginDependency>? dependencies,
        string kind,
        List<PluginManifestIssue> issues)
    {
        if (dependencies is null)
        {
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dependency in dependencies)
        {
            if (dependency is null)
            {
                issues.Add(new PluginManifestIssue($"dependencies.{kind}", "依赖项不能为空。"));
                continue;
            }

            if (string.IsNullOrWhiteSpace(dependency.Id))
            {
                issues.Add(new PluginManifestIssue($"dependencies.{kind}", "依赖 id 不能为空。"));
                continue;
            }

            if (string.Equals(dependency.Id, manifest.Id, StringComparison.Ordinal))
            {
                issues.Add(new PluginManifestIssue($"dependencies.{kind}", $"插件 {manifest.Id} 不能依赖自身。"));
            }

            if (!seen.Add(dependency.Id))
            {
                issues.Add(new PluginManifestIssue(
                    $"dependencies.{kind}",
                    $"依赖 {dependency.Id} 在 {kind} 列表中重复声明。"));
            }

            if (!VersionRangeSpec.TryParse(dependency.VersionRange, out _))
            {
                issues.Add(new PluginManifestIssue(
                    $"dependencies.{kind}",
                    $"依赖 {dependency.Id} 的版本范围非法：{dependency.VersionRange}。"));
            }
        }
    }

    private static bool IsValidId(string id)
    {
        if (id.Length == 0 || !(char.IsAsciiLetterLower(id[0]) || char.IsAsciiDigit(id[0])))
        {
            return false;
        }

        foreach (var ch in id)
        {
            if (!(char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) || ch is '.' or '_' or '-'))
            {
                return false;
            }
        }

        return true;
    }
}
