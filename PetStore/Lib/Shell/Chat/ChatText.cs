using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace StillDeep.Examples.PetStore.Shell.Chat;

/// <summary>
/// A bubble's text. An assistant reply (<see cref="Rich"/>) keeps its safe formatting: bold, italic, code and bullets
/// become styled runs of text; a link or an image keeps only its text, a heading becomes bold. A colleague's message
/// shows as is.
/// </summary>
public partial class ChatText : TextBlock
{
    /// <summary>Styled like a TextBlock: the theme's classes (muted...) apply to it.</summary>
    protected override Type StyleKeyOverride => typeof(TextBlock);

    public static readonly StyledProperty<string?> SourceProperty = AvaloniaProperty.Register<ChatText, string?>(nameof(Source));

    public static readonly StyledProperty<bool> RichProperty = AvaloniaProperty.Register<ChatText, bool>(nameof(Rich));

    public ChatText() => TextWrapping = TextWrapping.Wrap;

    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public bool Rich
    {
        get => GetValue(RichProperty);
        set => SetValue(RichProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty || change.Property == RichProperty) Build();
    }

    private void Build()
    {
        Inlines ??= [];
        Inlines.Clear();
        string text = Source ?? string.Empty;
        if (!Rich)
        {
            Inlines.Add(new Run(text));
            return;
        }
        bool first = true;
        foreach (string raw in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            if (Fence().IsMatch(raw)) continue;
            if (!first) Inlines.Add(new LineBreak());
            first = false;
            string line = LinkOrImage().Replace(raw, m => m.Groups["text"].Value);
            if (Heading().Match(line) is { Success: true } heading)
            {
                Inlines.Add(new Run(heading.Groups["title"].Value) { FontWeight = FontWeight.Bold });
                continue;
            }
            if (Bullet().Match(line) is { Success: true } bullet)
            {
                Inlines.Add(new Run(bullet.Groups["indent"].Value + "• "));
                line = bullet.Groups["rest"].Value;
            }
            int at = 0;
            foreach (Match part in Inline().Matches(line))
            {
                if (part.Index > at) Inlines.Add(new Run(line[at..part.Index]));
                Run run = new(part.Groups["strong"].Success ? part.Groups["strong"].Value
                    : part.Groups["code"].Success ? part.Groups["code"].Value
                    : part.Groups["em"].Value);
                if (part.Groups["strong"].Success) run.FontWeight = FontWeight.Bold;
                else if (part.Groups["code"].Success) run.FontFamily = new FontFamily("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace");
                else run.FontStyle = FontStyle.Italic;
                Inlines.Add(run);
                at = part.Index + part.Length;
            }
            if (at < line.Length) Inlines.Add(new Run(line[at..]));
        }
    }

    /// <summary>Bold (**x**, __x__), code (`x`), italic (*x*, _x_), in that order.</summary>
    [GeneratedRegex(@"\*\*(?<strong>[^*\n]+?)\*\*|__(?<strong>[^_\n]+?)__|`(?<code>[^`\n]+?)`|(?<![\w*])\*(?<em>[^*\s][^*\n]*?)\*(?![\w*])|(?<![\w_])_(?<em>[^_\s][^_\n]*?)_(?![\w_])", RegexOptions.CultureInvariant)]
    private static partial Regex Inline();

    [GeneratedRegex(@"!?\[(?<text>[^\]\n]*)\]\([^)\n]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex LinkOrImage();

    [GeneratedRegex(@"^(?<indent>\s*)(?:[*+-]|•)\s+(?<rest>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Bullet();

    [GeneratedRegex(@"^\s{0,3}#{1,6}\s+(?<title>.+?)\s*#*\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\s{0,3}(?:```|~~~).*$", RegexOptions.CultureInvariant)]
    private static partial Regex Fence();
}
