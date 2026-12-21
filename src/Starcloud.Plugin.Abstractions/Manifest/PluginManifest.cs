namespace Starcloud.Plugin.Abstractions.Manifest;

public enum PluginRuntimeType
{
    DotNet,
    JavaScript,
    Python,
    Frontend,
}

public sealed record PluginDependency(string Id, string VersionRange);

public sealed record PluginManifest
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
    public string ApiVersion { get; init; } = PluginApiVersion.Current;
    public string? Description { get; init; }
    public required PluginRuntimeType RuntimeType { get; init; }
    public required string RuntimeEntry { get; init; }
    public IReadOnlyList<PluginDependency> RequiredDependencies { get; init; } = [];
    public IReadOnlyList<PluginDependency> OptionalDependencies { get; init; } = [];
    public IReadOnlyList<string> Permissions { get; init; } = [];
}

public static class PluginApiVersion
{
    public const string Current = "1";
    public static readonly IReadOnlySet<string> Supported = new HashSet<string>(StringComparer.Ordinal) { "1" };
}

public sealed record PluginManifestIssue(string Field, string Message);

public interface IManifestValidator
{
    IReadOnlyList<PluginManifestIssue> Validate(PluginManifest manifest);
}

public static class VersionRange
{
    public static bool IsValid(string? range)
    {
        if (string.IsNullOrWhiteSpace(range) || range.Trim() == "*")
        {
            return true;
        }

        var trimmed = range.Trim();
        foreach (var prefix in new[] { ">=", "<=", ">", "<", "^", "~" })
        {
            if (trimmed.StartsWith(prefix, StringComparison.Ordinal))
            {
                return TryParse(trimmed[prefix.Length..], out _);
            }
        }
        return TryParse(trimmed, out _);
    }

    public static bool Satisfies(string? version, string? range)
    {
        if (string.IsNullOrWhiteSpace(range) || range.Trim() == "*")
        {
            return true;
        }
        if (!TryParse(version, out var have))
        {
            return false;
        }

        var trimmed = range.Trim();
        if (trimmed.StartsWith("^", StringComparison.Ordinal))
        {
            return TryParse(trimmed[1..], out var min) && have >= min && (min.Major == 0 || have.Major == min.Major);
        }
        if (trimmed.StartsWith("~", StringComparison.Ordinal))
        {
            return TryParse(trimmed[1..], out var min) && have >= min && have.Major == min.Major && have.Minor == min.Minor;
        }
        if (trimmed.StartsWith(">=", StringComparison.Ordinal))
        {
            return TryParse(trimmed[2..], out var min) && have >= min;
        }
        if (trimmed.StartsWith("<=", StringComparison.Ordinal))
        {
            return TryParse(trimmed[2..], out var max) && have <= max;
        }
        if (trimmed.StartsWith(">", StringComparison.Ordinal))
        {
            return TryParse(trimmed[1..], out var min) && have > min;
        }
        if (trimmed.StartsWith("<", StringComparison.Ordinal))
        {
            return TryParse(trimmed[1..], out var max) && have < max;
        }
        return TryParse(trimmed, out var exact) && have == exact;
    }

    public static bool TryParse(string? text, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var normalized = text.Trim().TrimStart('v', 'V');
        var cut = normalized.IndexOfAny(['-', '+']);
        if (cut >= 0)
        {
            normalized = normalized[..cut];
        }
        if (!Version.TryParse(normalized, out var parsed))
        {
            return false;
        }
        version = new Version(
            Math.Max(parsed.Major, 0),
            Math.Max(parsed.Minor, 0),
            Math.Max(parsed.Build, 0),
            Math.Max(parsed.Revision, 0));
        return true;
    }
}
