using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// A line's quantity; the result is the typed quantity, or null if the dialog is closed without applying. The engine
/// alone knows which items sell in decimals (an item in bulk may name no unit) and refuses the others.
/// </summary>
[PublicPage]
public partial class QuantityDialog : PosDialog
{
    public QuantityDialog(PosContext context, string itemName, decimal current, string? saleUnit) : base(context)
    {
        InitializeComponent();
        Title = L("Quantité", "Quantity");
        ItemName.Text = itemName;
        QuantityLabel.Text = string.IsNullOrEmpty(saleUnit) ? L("Quantité (unités)", "Quantity (units)") : L($"Quantité ({saleUnit})", $"Quantity ({saleUnit})");
        Quantity.Text = Lang.QuantityInput(current);
        FirstField = Quantity;
        SetFooter(L("Appliquer", "Apply"), ApplyAsync);
    }

    private Task ApplyAsync()
    {
        if (!Lang.TryRead(Quantity.Text, L("Quantité", "Quantity"), out decimal quantity, out string? error, quantity: true))
        {
            Fail(error!, Quantity);
        }
        else if (quantity <= 0)
        {
            Fail(L("La quantité doit être positive ; pour enlever l'article, utilisez Retirer.", "The quantity must be positive; to take the item off, use Remove."), Quantity);
        }
        else
        {
            Close((decimal?)quantity);
        }
        return Task.CompletedTask;
    }
}
