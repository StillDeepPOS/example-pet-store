// R14 bans double for money; Avalonia measures layout in double pixels, so this panel must use it.
#pragma warning disable RS0030

using Avalonia;
using Avalonia.Controls;

namespace StillDeep.Examples.PetStore.Shell.Ui;

/// <summary>
/// Grid of tiles fitted to the width, like <c>repeat(auto-fill, minmax(...))</c> on the web: as many columns as
/// <see cref="MinItemWidth"/> allows, widened to fill the row, without an empty band on the right.
/// </summary>
public class FillWrapPanel : WrapPanel
{
    public static readonly StyledProperty<double> MinItemWidthProperty =
        AvaloniaProperty.Register<FillWrapPanel, double>(nameof(MinItemWidth), 160);

    public double MinItemWidth
    {
        get => GetValue(MinItemWidthProperty);
        set => SetValue(MinItemWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (!double.IsInfinity(availableSize.Width) && availableSize.Width > 0)
        {
            double room = availableSize.Width;
            int columns = Math.Max(1, (int)((room + ItemSpacing) / (MinItemWidth + ItemSpacing)));
            double width = Math.Floor((room - (ItemSpacing * (columns - 1))) / columns);
            if (!width.Equals(ItemWidth)) ItemWidth = width;
        }
        return base.MeasureOverride(availableSize);
    }
}
