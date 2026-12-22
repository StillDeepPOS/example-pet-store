using Avalonia.Media;
using Avalonia.Media.Imaging;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Catalog;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// An item tile's look: catalogue colours (background and ink readable on it) and photo read through the contract
/// (<c>CatalogService.GetMedia</c>), decoded at a tile's size and kept in memory.
/// </summary>
public static class TileArt
{
    private const int MaxKept = 400;

    /// <summary>Decoding width: enough for a tile or a record, without keeping the full-resolution image.</summary>
    private const int DecodeWidth = 480;

    private static readonly Dictionary<string, Bitmap> Images = new(StringComparer.Ordinal);
    private static readonly Queue<string> Arrivals = new();
    private static readonly Lock Gate = new();

    /// <summary>Catalogue background; null without a catalogue colour (the post's theme).</summary>
    public static IBrush? Back(string? backColor) => Brush(backColor);

    /// <summary>Catalogue ink, otherwise the one (dark or light) that reads best on the background; null without a background.</summary>
    public static IBrush? Ink(string? backColor, string? foreColor)
    {
        if (Brush(foreColor) is { } fore) return fore;
        return DisplayColor.TryNormalize(backColor, out string? back) && back is not null ? Brush(InkOn(back)) : null;
    }

    /// <summary>Image already read for this address; null as long as it is not.</summary>
    public static Bitmap? Known(string? url)
    {
        if (url is null) return null;
        lock (Gate) return Images.GetValueOrDefault(url);
    }

    /// <summary>
    /// The item's image; null without an image or if it does not decode. Throws <see cref="RpcException"/> when the post does
    /// not answer: the tile keeps its place and the image is asked for again later.
    /// </summary>
    public static async Task<Bitmap?> LoadAsync(IntelligenceClient client, string? url)
    {
        ArgumentNullException.ThrowIfNull(client);
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (Known(url) is { } known) return known;
        if (await MediaCore.ReadAsync(client, url) is not { } content) return null;
        Bitmap image;
        try
        {
            using MemoryStream bytes = new(content);
            image = Bitmap.DecodeToWidth(bytes, DecodeWidth);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or IOException)
        {
            // Format the post cannot decode: the tile keeps its colour.
            return null;
        }
        lock (Gate)
        {
            if (Images.TryAdd(url, image)) Arrivals.Enqueue(url);
            // Full: the oldest go one by one, never the whole cache.
            while (Images.Count > MaxKept && Arrivals.TryDequeue(out string? oldest)) Images.Remove(oldest);
        }
        return image;
    }

    private static SolidColorBrush? Brush(string? color)
        => DisplayColor.TryNormalize(color, out string? normalized) && Color.TryParse(normalized, out Color parsed) ? new SolidColorBrush(parsed) : null;

    private static string InkOn(string back)
    {
        (byte r, byte g, byte b) = DisplayColor.ToRgb(back);
        decimal luminance = Luminance(r, g, b);
        decimal dark = Contrast(luminance, Luminance(0x11, 0x13, 0x16));
        decimal light = Contrast(luminance, Luminance(0xF7, 0xF8, 0xFA));
        return dark >= light ? "#111316" : "#F7F8FA";
    }

    private static decimal Contrast(decimal first, decimal second)
    {
        decimal a = first + 0.05m;
        decimal b = second + 0.05m;
        return a > b ? a / b : b / a;
    }

    private static decimal Luminance(byte r, byte g, byte b)
        => (0.2126m * Linear(r)) + (0.7152m * Linear(g)) + (0.0722m * Linear(b));

    // WCAG sRGB curve approximated by 0.7 c^2 + 0.3 c^3 without floating point (R14).
    private static decimal Linear(byte channel)
    {
        decimal c = channel / 255m;
        return (0.7m * c * c) + (0.3m * c * c * c);
    }
}
