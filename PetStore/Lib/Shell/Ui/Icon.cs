// no-double exception (file): Avalonia sizes and strokes (double API), no amount.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace StillDeep.Examples.PetStore.Shell.Ui;

/// <summary>
/// Line icon (Theme/Icons.axaml): <c>&lt;ui:Icon Kind="vente" /&gt;</c>. It takes the colour of the neighbouring text (the
/// one of the button carrying it), like the web's <c>currentColor</c>. 20 px by default, 16 when small.
/// </summary>
public sealed class Icon : Control
{
    public static readonly StyledProperty<string> KindProperty = AvaloniaProperty.Register<Icon, string>(nameof(Kind), string.Empty);

    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<Icon, double>(nameof(Size), 20);

    static Icon()
    {
        AffectsRender<Icon>(KindProperty, TextElement.ForegroundProperty);
        AffectsMeasure<Icon>(SizeProperty);
    }

    /// <summary>The icon's name, as in Icon.razor: vente, clients, plus, check...</summary>
    public string Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    public override void Render(DrawingContext context)
    {
        if (Kind.Length == 0 || !this.TryFindResource(ResourceKey(Kind), ActualThemeVariant, out object? found) || found is not Geometry geometry) return;
        double scale = Size / 24;
        Pen pen = new(TextElement.GetForeground(this), 1.7, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(null, pen, geometry);
        }
    }

    /// <summary>« client-plus » becomes the key Icon.ClientPlus.</summary>
    private static string ResourceKey(string kind)
        => "Icon." + string.Concat(kind.Split('-').Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
}
