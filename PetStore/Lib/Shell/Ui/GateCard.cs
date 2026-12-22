using Avalonia;
using Avalonia.Controls;

namespace StillDeep.Examples.PetStore.Shell.Ui;

/// <summary>The post's entry card (sign-in, shift opening, pause): its template is in Theme/Controls.axaml.</summary>
public class GateCard : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<GateCard, string?>(nameof(Title));

    public static readonly StyledProperty<string?> SubtitleProperty = AvaloniaProperty.Register<GateCard, string?>(nameof(Subtitle));

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }
}
