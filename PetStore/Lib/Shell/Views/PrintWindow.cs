// no-double exception (file): Avalonia sizes (double API), no amount.
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using StillDeep.Intelligence.Client;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Print from the demo printer (posts without a printer, Linux): the pages as the paper would output them, at their size,
/// in a window that closes by itself after 10 seconds. Nothing is kept.
/// </summary>
public sealed class PrintWindow : Window
{
    /// <summary>Screen pixels per millimetre of paper (96 dpi).</summary>
    private const double PixelsPerMillimetre = 96 / 25.4;

    public PrintWindow(PrintPreview print, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(print);
        ArgumentNullException.ThrowIfNull(lang);
        Title = print.Titles.TryGetValue(lang.Culture.TwoLetterISOLanguageName, out string? translated) ? translated : print.Title;
        SizeToContent = SizeToContent.WidthAndHeight;
        MaxHeight = 900;
        CanResize = false;
        StackPanel pages = new() { Spacing = 12, Margin = new Avalonia.Thickness(16) };
        foreach (StillDeep.Intelligence.Contracts.V1.PrintingPreviewPage page in print.Pages)
        {
            using MemoryStream png = new(page.Png.ToByteArray());
            pages.Children.Add(new Image
            {
                Source = new Bitmap(png),
                Width = page.WidthMicrons / 1000.0 * PixelsPerMillimetre,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
        }
        Content = new ScrollViewer { Content = pages };
        DispatcherTimer.RunOnce(Close, TimeSpan.FromSeconds(10));
    }
}
