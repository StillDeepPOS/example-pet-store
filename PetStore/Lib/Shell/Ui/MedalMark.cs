// no-double exception (file): Avalonia sizes and strokes (double API), no amount.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace StillDeep.Examples.PetStore.Shell.Ui;

/// <summary>
/// The pet store's mark (web/Components/Shell/MedalMark.razor): the brass collar medal, its ring and the engraved paw,
/// drawn on 44 x 44 and scaled to the requested size. A post with its own logo (<see cref="PostDesign.Logo"/>) shows it instead.
/// </summary>
public sealed class MedalMark : Control
{
    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<MedalMark, double>(nameof(Size), 44);

    /// <summary>Resource key of the post's logo, set by the application.</summary>
    internal const string LogoKey = "PostLogo";

    private static readonly Geometry Paw = Geometry.Parse(
        "M13.5,23.4 A2.1,2.1 0 1 1 17.7,23.4 A2.1,2.1 0 1 1 13.5,23.4 Z M17.3,19 A2.1,2.1 0 1 1 21.5,19 A2.1,2.1 0 1 1 17.3,19 Z "
        + "M22.5,19 A2.1,2.1 0 1 1 26.7,19 A2.1,2.1 0 1 1 22.5,19 Z M26.3,23.4 A2.1,2.1 0 1 1 30.5,23.4 A2.1,2.1 0 1 1 26.3,23.4 Z "
        + "M22 25 C24.9 25 27.9 29.6 26.9 32 C26.1 33.8 23.8 33.2 22 32.7 C20.2 33.2 17.9 33.8 17.1 32 C16.1 29.6 19.1 25 22 25 Z");

    static MedalMark() => AffectsMeasure<MedalMark>(SizeProperty);

    /// <summary>A logo file is larger than its place: averaged down, not sampled.</summary>
    public MedalMark() => RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);

    public double Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
        => Logo is { Size: { Height: > 0 } size } ? new(Size * size.Width / size.Height, Size) : new(Size, Size);

    public override void Render(DrawingContext context)
    {
        if (Logo is { } logo)
        {
            context.DrawImage(logo, new Rect(DesiredSize));
            return;
        }
        IBrush laiton = Brush("LaitonBrush");
        IBrush edge = Brush("LaitonEdgeBrush");
        double scale = Size / 44;
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            context.DrawEllipse(null, new Pen(edge, 2.4), new Point(22, 6.5), 4, 4);
            context.DrawEllipse(laiton, new Pen(edge, 1.2), new Point(22, 25.5), 15.5, 15.5);
            context.DrawGeometry(Brush("OnLaitonBrush"), null, Paw);
        }
    }

    /// <summary>Light or dark theme changed: the medal takes the other palette's brass, the logo its other file, perhaps of another width.</summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ThemeVariantScope.ActualThemeVariantProperty) return;
        InvalidateMeasure();
        InvalidateVisual();
    }

    private IImage? Logo => this.TryFindResource(LogoKey, ActualThemeVariant, out object? found) ? found as IImage : null;

    private IBrush Brush(string key)
        => this.TryFindResource(key, ActualThemeVariant, out object? found) && found is IBrush brush ? brush : Brushes.Goldenrod;
}
