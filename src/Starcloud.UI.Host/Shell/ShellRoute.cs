using Avalonia;
using Avalonia.Controls;

namespace Starcloud.UI.Host;

public sealed record ShellRoute(string Id, string Name, string Glyph, Func<Control> CreatePage, string? IconKind = null, bool InNav = true)
{
    public bool HasGlyph => IconKind is null;
    public bool IsLab => IconKind == "lab";
    public bool IsProjection => IconKind == "projection";
    public bool IsNova => IconKind == "nova";
    public bool IsSectionStart => string.Equals(Id, "accounts", StringComparison.OrdinalIgnoreCase);
    public Thickness NavigationMargin => IsSectionStart ? new Thickness(0, 11, 0, 2) : new Thickness(0, 2);
}
