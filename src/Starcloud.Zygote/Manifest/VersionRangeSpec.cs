namespace Starcloud.Zygote.Manifest;

public sealed record VersionRangeSpec(int Major, int Minor, int Patch, string Operator)
{
    public static VersionRangeSpec Any { get; } = new(0, 0, 0, "*");

    public bool Satisfies(Version version)
    {
        if (Operator == "*")
        {
            return true;
        }

        var cmp = Compare(version, new Version(Major, Math.Max(0, Minor), Math.Max(0, Patch)));
        return Operator switch
        {
            "=" => cmp == 0,
            ">" => cmp > 0,
            ">=" => cmp >= 0,
            "<" => cmp < 0,
            "<=" => cmp <= 0,
            "^" => cmp >= 0 && version.Major == Major,
            "~" => cmp >= 0 && version.Major == Major && version.Minor == Minor,
            _ => false,
        };
    }

    public static bool TryParse(string? text, out VersionRangeSpec range)
    {
        range = Any;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text.Trim();
        if (trimmed == "*")
        {
            return true;
        }

        var op = "=";
        var body = trimmed;
        foreach (var prefix in new[] { ">=", "<=", ">", "<", "=", "^", "~" })
        {
            if (trimmed.StartsWith(prefix, StringComparison.Ordinal))
            {
                op = prefix;
                body = trimmed[prefix.Length..].Trim();
                break;
            }
        }

        if (body.StartsWith('v') || body.StartsWith('V'))
        {
            body = body[1..];
        }

        var dash = body.IndexOfAny(new[] { '-', '+' });
        if (dash >= 0)
        {
            body = body[..dash];
        }

        var parts = body.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 1 or > 3)
        {
            return false;
        }

        if (!int.TryParse(parts[0], out var major) || major < 0)
        {
            return false;
        }

        var minor = 0;
        var patch = 0;
        if (parts.Length >= 2 && (!int.TryParse(parts[1], out minor) || minor < 0))
        {
            return false;
        }

        if (parts.Length >= 3 && (!int.TryParse(parts[2], out patch) || patch < 0))
        {
            return false;
        }

        range = new VersionRangeSpec(major, minor, patch, op);
        return true;
    }

    public static bool TryParseVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (!TryParse(text, out var spec) || spec.Operator != "=")
        {
            return false;
        }

        version = new Version(spec.Major, spec.Minor, spec.Patch);
        return true;
    }

    private static int Compare(Version left, Version right)
    {
        var l = new Version(left.Major, Math.Max(0, left.Minor), Math.Max(0, left.Build));
        var r = new Version(right.Major, Math.Max(0, right.Minor), Math.Max(0, right.Build));
        return l.CompareTo(r);
    }
}
