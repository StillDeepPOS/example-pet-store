using Avalonia.Controls;
using Avalonia.Layout;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>Choice made (<see cref="Choice.Chosen"/> null for « Aucun emplacement »); null if the dialog is closed without choosing.</summary>
[SignedInPage]
public partial class LocationPickerDialog : PosDialog
{
    public sealed record Choice(StayOccupiedLocation? Chosen);

    /// <param name="occupied">Locations occupied right now (<c>StayService.ListOccupiedLocations</c>).</param>
    /// <param name="current">Location already chosen for the reservation (its <c>location_id</c>).</param>
    public LocationPickerDialog(PosContext context, IEnumerable<StayOccupiedLocation> occupied, string? current) : base(context)
    {
        ArgumentNullException.ThrowIfNull(occupied);
        InitializeComponent();
        Title = L("Emplacement loué", "Rented site");
        Help.Text = L("L'occupant de l'emplacement choisi devient le client de la réservation.", "The occupant of the chosen site becomes the customer of the reservation.");
        foreach (StayOccupiedLocation location in occupied)
        {
            Button item = new()
            {
                Classes = { location.LocationId == current ? "selected" : "action" },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Content = new TextBlock { Text = Describe(location), TextWrapping = Avalonia.Media.TextWrapping.Wrap },
            };
            item.Click += (_, _) => Close(new Choice(location));
            Locations.Children.Add(item);
        }
        NoneButton.Content = L("Aucun emplacement", "No site");
        NoneButton.IsVisible = current is not null;
        NoneButton.Click += (_, _) => Close(new Choice(null));
        CancelButton.Content = L("Annuler", "Cancel");
        CancelButton.Click += (_, _) => Close();
    }

    private string Describe(StayOccupiedLocation location)
        => $"{location.LocationName}   {location.MemberDisplayName}"
            + (location.EndsAt is { } ends ? L(" - jusqu'au ", " - until ") + Screen.Format.DateTimeLabel(ends) : string.Empty);
}
