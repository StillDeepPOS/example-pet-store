using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>A line's quantity; the result is the typed quantity, or null if the dialog is closed without applying.</summary>
[PublicPage]
public partial class QuantityDialog : PosDialog
{
    private readonly string? _saleUnit;

    public QuantityDialog(PosContext context, string itemName, decimal current, string? saleUnit) : base(context)
    {
        _saleUnit = saleUnit;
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
        else if (string.IsNullOrEmpty(_saleUnit) && !decimal.IsInteger(quantity))
        {
            Fail(L("Cet article se vend à l'unité : quantité entière seulement.", "This item is sold by the unit: whole quantities only."), Quantity);
        }
        else
        {
            Close((decimal?)quantity);
        }
        return Task.CompletedTask;
    }
}
