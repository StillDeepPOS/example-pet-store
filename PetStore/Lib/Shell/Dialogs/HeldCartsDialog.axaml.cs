using Avalonia.Input;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>Resuming a parked cart; the result is its <c>cart_id</c>, or null if the dialog is closed.</summary>
[RequiresPermission("cart.search")]
public partial class HeldCartsDialog : PosDialog
{
    private readonly List<SavedCart> _held;

    public HeldCartsDialog(PosContext context, IEnumerable<SavedCart> held) : base(context)
    {
        InitializeComponent();
        Title = L("Paniers en attente", "Carts on hold");
        _held = [.. held.OrderByDescending(c => c.SavedAt)];
        Carts.ItemsSource = _held.Select(Describe).ToList();
        Carts.SelectedIndex = _held.Count > 0 ? 0 : -1;
        EmptyText.Text = L("Aucun panier en attente.", "No carts on hold.");
        EmptyText.IsVisible = _held.Count == 0;
        SetFooter(L("Reprendre", "Resume"), ResumeAsync, L("Fermer", "Close"));
    }

    private string Describe(SavedCart cart)
        => (string.IsNullOrWhiteSpace(cart.Label) ? L("Sans libellé", "No label") : cart.Label)
            + $"   {Lang.Count(cart.LineCount)} {L("article(s)", cart.LineCount == 1 ? "item" : "items")}   {Screen.Format.Money(cart.GrandTotalSnapshot)}"
            + $"   {Screen.Format.DateTimeLabel(cart.SavedAt)}";

    private Task ResumeAsync()
    {
        if (Carts.SelectedIndex >= 0) Close(_held[Carts.SelectedIndex].CartId);
        else Fail(L("Choisissez un panier.", "Choose a cart."));
        return Task.CompletedTask;
    }

    private async void OnDoubleTapped(object? sender, TappedEventArgs e) => await ResumeAsync();
}
