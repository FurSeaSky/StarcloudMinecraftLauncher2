using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Starcloud.UI.Host.Views.Controls;

public static partial class NovaMarkdown
{
    public static readonly AttachedProperty<string?> TextProperty =
        AvaloniaProperty.RegisterAttached<SelectableTextBlock, string?>("Text", typeof(NovaMarkdown));

    static NovaMarkdown() => TextProperty.Changed.AddClassHandler<SelectableTextBlock>(
        (target, change) => Render(target, change.GetNewValue<string?>()));

    public static string? GetText(SelectableTextBlock target) => target.GetValue(TextProperty);
    public static void SetText(SelectableTextBlock target, string? text) => target.SetValue(TextProperty, text);

    private readonly record struct Block(int Kind, string Text, int Level, string Marker);
    private readonly record struct Inline(int Kind, string Text, string? Url);
    private const int Plain = 0, Heading = 1, Quote = 2, ListItem = 3, Code = 4;
    private const int InlinePlain = 0, Bold = 1, Italic = 2, CodeInline = 3, Strike = 4, Link = 5;

    public static void Render(SelectableTextBlock target, string? markdown)
    {
        var inlines = new InlineCollection();
        var first = true;
        foreach (var block in ParseBlocks(markdown ?? ""))
        {
            if (!first) { inlines.Add(new LineBreak()); inlines.Add(new LineBreak()); }
            first = false;
            if (block.Kind == ListItem) inlines.Add(new Run(block.Marker + " "));
            if (block.Kind == Quote) inlines.Add(new Run("│ "));
            foreach (var token in ParseInlines(block.Text))
            {
                var text = token.Kind == Link && token.Url is { Length: > 0 } ? token.Text + " (" + token.Url + ")" : token.Text;
                var run = new Run(text);
                if (block.Kind == Heading || token.Kind == Bold) run.FontWeight = FontWeight.Bold;
                if (block.Kind == Heading) run.FontSize = target.FontSize + Math.Max(1, 7 - block.Level);
                if (block.Kind == Code || token.Kind == CodeInline) run.FontFamily = FontFamily.Parse("Consolas, monospace");
                if (block.Kind == Quote || token.Kind == Italic) run.FontStyle = FontStyle.Italic;
                if (token.Kind == Strike) run.TextDecorations = TextDecorations.Strikethrough;
                inlines.Add(run);
            }
        }
        target.Inlines = inlines;
    }

    private static List<Block> ParseBlocks(string markdown)
    {
        var blocks = new List<Block>();
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var inCode = false;
        var code = new List<string>();
        foreach (var raw in lines)
        {
            if (raw.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                if (inCode) { blocks.Add(new Block(Code, string.Join("\n", code), 0, "")); code.Clear(); }
                inCode = !inCode;
                continue;
            }
            if (inCode) { code.Add(raw); continue; }
            var line = raw.TrimEnd();
            if (string.IsNullOrWhiteSpace(line)) { blocks.Add(new Block(Plain, "", 0, "")); continue; }
            var heading = HeadingRegex().Match(line);
            if (heading.Success) { blocks.Add(new Block(Heading, heading.Groups[2].Value, heading.Groups[1].Value.Length, "")); continue; }
            if (line.StartsWith('>')) { blocks.Add(new Block(Quote, line.TrimStart('>').TrimStart(), 0, "")); continue; }
            var list = ListRegex().Match(line);
            if (list.Success) { blocks.Add(new Block(ListItem, list.Groups[2].Value, 0, list.Groups[1].Value)); continue; }
            blocks.Add(new Block(Plain, line, 0, ""));
        }
        if (inCode) blocks.Add(new Block(Code, string.Join("\n", code), 0, ""));
        return blocks;
    }

    private static List<Inline> ParseInlines(string text)
    {
        var tokens = new List<Inline>();
        var position = 0;
        foreach (Match match in InlineRegex().Matches(text))
        {
            if (match.Index > position) tokens.Add(new Inline(InlinePlain, text[position..match.Index], null));
            var value = match.Value;
            if (value.StartsWith("`")) tokens.Add(new Inline(CodeInline, value.Trim('`'), null));
            else if (value.StartsWith("**")) tokens.Add(new Inline(Bold, value.Trim('*'), null));
            else if (value.StartsWith("~~")) tokens.Add(new Inline(Strike, value.Trim('~'), null));
            else if (value.StartsWith("*")) tokens.Add(new Inline(Italic, value.Trim('*'), null));
            else
            {
                var link = LinkRegex().Match(value);
                tokens.Add(new Inline(Link, link.Groups[1].Value, link.Groups[2].Value));
            }
            position = match.Index + match.Length;
        }
        if (position < text.Length) tokens.Add(new Inline(InlinePlain, text[position..], null));
        return tokens;
    }

    [GeneratedRegex(@"^(#{1,6})\s+(.*)$")]
    private static partial Regex HeadingRegex();
    [GeneratedRegex(@"^(\s*)([-*+]|\d+\.)\s+(.*)$")]
    private static partial Regex ListRegex();
    [GeneratedRegex(@"`[^`]+`|\*\*[^*]+\*\*|~~[^~]+~~|\*[^*]+\*|\[[^\]]+\]\([^)]+\)")]
    private static partial Regex InlineRegex();
    [GeneratedRegex(@"^\[([^\]]+)\]\(([^)]+)\)$")]
    private static partial Regex LinkRegex();
}
