using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using StillDeep.Intelligence.Client;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Ui;

/// <summary>
/// Photo of an item or an animal, read through the contract (<see cref="TileArt"/>) from its address (<see cref="Url"/>).
/// Empty as long as it is not read: the tile keeps its colour, the avatar its initial.
/// </summary>
public class MediaImage : Image
{
    /// <summary>Styled like an Image.</summary>
    protected override Type StyleKeyOverride => typeof(Image);

    public static readonly StyledProperty<string?> UrlProperty = AvaloniaProperty.Register<MediaImage, string?>(nameof(Url));

    /// <summary>The post's contract client, set once at opening (<see cref="PetStoreApp"/>).</summary>
    public static IntelligenceClient? Client { get; set; }

    public string? Url
    {
        get => GetValue(UrlProperty);
        set => SetValue(UrlProperty, value);
    }

    /// <summary>The photo is on screen (the avatar then hides its initial).</summary>
    public bool HasImage => Source is not null;

    public event EventHandler? ImageChanged;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == UrlProperty) _ = ShowAsync(Url);
    }

    private async Task ShowAsync(string? url)
    {
        Show(TileArt.Known(url));
        if (Source is not null || string.IsNullOrWhiteSpace(url) || Client is not { } client) return;
        Bitmap? image;
        try
        {
            image = await TileArt.LoadAsync(client, url);
        }
        catch (RpcException)
        {
            // Post unreachable: the photo is asked for again at the next display.
            return;
        }
        // Another address took its place during the read (reused list): the most recent wins.
        if (string.Equals(url, Url, StringComparison.Ordinal)) Show(image);
    }

    private void Show(Bitmap? image)
    {
        Source = image;
        ImageChanged?.Invoke(this, EventArgs.Empty);
    }
}
