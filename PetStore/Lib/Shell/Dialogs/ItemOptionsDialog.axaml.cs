using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Details asked before adding an item: weight, open price, rental. Dates are typed in the store's time (its day and time,
/// read from the post by <see cref="ItemDetails"/>); the post converts them before the add.
/// </summary>
[SignedInPage]
public partial class ItemOptionsDialog : PosDialog
{
    private readonly Product _product;

    /// <summary>
    /// Details entered: quantity, open price typed in cents (null at a fixed price), note, and for a rental its return in the
    /// store's time (null for a sold item) and its deposit in cents.
    /// </summary>
    public sealed record Details(decimal Quantity, long? UnitPriceCents, string? Note, DateTime? RentalDue, long RentalDepositCents);

    /// <param name="now">The store's time now (and its day): starting point of a rental's return.</param>
    public ItemOptionsDialog(PosContext context, Product product, DateTime now) : base(context)
    {
        _product = product;
        InitializeComponent();
        Title = product.DisplayName;
        QuantityLabel.Text = L("Quantité", "Quantity") + " (" + (string.IsNullOrEmpty(product.SaleUnit) ? L("unités", "units") : product.SaleUnit) + ")";
        PriceLabel.Text = L("Prix", "Price");
        DueLabel.Text = L("Retour prévu", "Expected return");
        DepositLabel.Text = L("Dépôt (vide = aucun)", "Deposit (empty = none)");
        NoteLabel.Text = L("Note", "Note");

        QuantityPanel.IsVisible = !product.IsIntegerQuantity;
        PricePanel.IsVisible = product.PricingKind == PricingKind.Variable;
        RentalPanel.IsVisible = product.SaleKind == "rental";
        Quantity.Text = product.MatchedPackQuantity is { MilliUnits: > 0 } pack ? Screen.Format.QuantityInput(ScreenFormat.Units(pack)) : "1";
        Price.Text = Lang.AmountInput(product.BasePrice?.Cents ?? 0);
        Deposit.Text = Lang.AmountInput(0);
        // As on the web: a fixed duration from the catalogue prefills the return; otherwise the employee picks the date (the time
        // offers 5 PM) and the engine refuses a rental without a return. The screen invents no due date.
        DueTime.SelectedTime = new TimeSpan(17, 0, 0);
        if (RentalLength.Minutes(product) > 0)
        {
            DateTime due = now.AddMinutes(RentalLength.Minutes(product));
            DueDate.SelectedDate = due.Date;
            DueTime.SelectedTime = new TimeSpan(due.Hour, due.Minute, 0);
        }

        FirstField = QuantityPanel.IsVisible ? Quantity : PricePanel.IsVisible ? Price : Note;
        SetFooter(L("Ajouter", "Add"), AddAsync);
    }

    private Task AddAsync()
    {
        decimal quantity;
        if (_product.IsIntegerQuantity)
        {
            quantity = _product.MatchedPackQuantity is { MilliUnits: > 0 } pack ? ScreenFormat.Units(pack) : 1m;
        }
        else
        {
            if (!Lang.TryRead(Quantity.Text, L("Quantité", "Quantity"), out quantity, out string? error, quantity: true)) return Refuse(error!, Quantity);
            if (quantity <= 0) return Refuse(L("La quantité doit être positive.", "The quantity must be positive."), Quantity);
        }

        long? unitPrice = null;
        if (_product.PricingKind == PricingKind.Variable)
        {
            if (!Lang.TryRead(Price.Text, L("Prix", "Price"), out decimal price, out string? error)) return Refuse(error!, Price);
            unitPrice = ScreenFormat.ToCents(price);
        }

        DateTime? due = null;
        long depositCents = 0;
        if (_product.SaleKind == "rental")
        {
            if (DueDate.SelectedDate is not { } date || DueTime.SelectedTime is not { } time)
            {
                return Refuse(Screen.Refusals.Of("rental_due_required") ?? string.Empty, null);
            }
            if (!Lang.TryRead(Deposit.Text, L("Dépôt", "Deposit"), out decimal deposit, out string? error, optional: true)) return Refuse(error!, Deposit);
            due = date.Date.Add(time);
            depositCents = ScreenFormat.ToCents(deposit);
        }

        Close(new Details(quantity, unitPrice, string.IsNullOrWhiteSpace(Note.Text) ? null : Note.Text, due, depositCents));
        return Task.CompletedTask;
    }

    private Task Refuse(string message, Avalonia.Controls.TextBox? field)
    {
        Fail(message, field);
        return Task.CompletedTask;
    }
}
