using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace StillDeep.Examples.PetStore.Shell.Ui;

/// <summary>
/// An animal's avatar (adoption, grooming, walks, customer file, cart): its photo when its record has one, otherwise the
/// initial of its name on a chip of stable colour. Its template is in Theme/Controls.axaml.
/// </summary>
public class PetAvatar : TemplatedControl
{
    public static readonly StyledProperty<string?> PetNameProperty = AvaloniaProperty.Register<PetAvatar, string?>(nameof(PetName));

    public static readonly StyledProperty<string?> PhotoUrlProperty = AvaloniaProperty.Register<PetAvatar, string?>(nameof(PhotoUrl));

    public static readonly DirectProperty<PetAvatar, string> InitialProperty =
        AvaloniaProperty.RegisterDirect<PetAvatar, string>(nameof(Initial), a => a.Initial);

    private string _initial = "?";

    public string? PetName
    {
        get => GetValue(PetNameProperty);
        set => SetValue(PetNameProperty, value);
    }

    /// <summary>The photo's address (<see cref="PetPhotos"/>); empty, the initial.</summary>
    public string? PhotoUrl
    {
        get => GetValue(PhotoUrlProperty);
        set => SetValue(PhotoUrlProperty, value);
    }

    public string Initial
    {
        get => _initial;
        private set => SetAndRaise(InitialProperty, ref _initial, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != PetNameProperty) return;
        string name = PetName?.Trim() ?? string.Empty;
        Initial = name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "?";
        // Stable colour of a name among three soft chips.
        int tone = name.Sum(c => c) % 3;
        Classes.Set("tone-1", tone == 0);
        Classes.Set("tone-2", tone == 1);
        Classes.Set("tone-3", tone == 2);
    }
}
