using Avalonia.Interactivity;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Rental return: condition on return (good, damaged, lost), deposit returned and late fees. The fees are the engine's
/// (<c>Rental.late_fee_due</c>), shown read-only: they do not go with the return, the engine records them itself. Damaged:
/// a note, and the employee lowers the deposit returned; no damage fee is invented. Returns the return to send
/// (<c>RentalService.ReturnRental</c>); null if the dialog is closed without saving.
/// </summary>
[SignedInPage]
public partial class RentalReturnDialog : PosDialog
{
    private readonly Rental _rental;

    private RentalReturnDialog(PosContext context, Rental rental) : base(context)
    {
        _rental = rental;
        InitializeComponent();
        Title = L("Retour de location", "Rental return");
        ItemName.Text = ItemText.Name(rental.ProductName);
        // Late: told by the post (out and due date passed), never by the machine's clock.
        DueText.Text = L("Échéance ", "Due ") + Screen.Format.DateTimeLabel(rental.DueAt) + (rental.IsOverdue ? L("   (en retard)", "   (overdue)") : string.Empty);
        StateLabel.Text = L("État au retour", "Condition at return");
        Good.Content = L("Bon état", "Good condition");
        Damaged.Content = L("Endommagé", "Damaged");
        Lost.Content = L("Perdu", "Lost");
        FeeLabel.Text = L("Frais de retard", "Late fee");
        DepositLabel.Text = L("Dépôt remis au client", "Deposit returned to the customer");
        DamagedHint.Text = L("Gardez la part du dépôt qui couvre le dommage.", "Keep the part of the deposit that covers the damage.");
        NotesLabel.Text = L("Note", "Note");
        // The deposit paid, ready to edit: « 12,50 » or « 12.50 » depending on the post's language.
        Deposit.Text = ScreenFormat.ToDecimal(rental.Deposit?.Cents ?? 0).ToString("0.00", Lang.Culture);
        ShowState();
        FirstField = Deposit;
        SetFooter(L("Enregistrer le retour", "Record the return"), SaveAsync);
    }

    public static Task<ReturnRentalRequest?> ShowAsync(PosContext context, Rental rental)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rental);
        return context.ShowDialogAsync<ReturnRentalRequest>(new RentalReturnDialog(context, rental));
    }

    private void OnStateChanged(object? sender, RoutedEventArgs e) => ShowState();

    /// <summary>The engine's late fees at the time of the read; a lost item has none.</summary>
    private void ShowState()
    {
        if (FeeText is null) return;
        FeeText.Text = Lost.IsChecked == true ? L("Aucun : article perdu", "None: item lost")
            : _rental.LateFeeDue is { Total.Cents: > 0 } due
                ? Screen.Format.Money(due.Total) + L(" (calculés par le poste, ajoutés à la vente)", " (computed by the register, added to the sale)")
                : L("Aucun", "None");
        DamagedHint.IsVisible = Damaged.IsChecked == true;
    }

    private Task SaveAsync()
    {
        if (!Lang.TryRead(Deposit.Text, L("Dépôt remis", "Deposit returned"), out decimal deposit, out string? error, optional: true))
        {
            Fail(error!, Deposit);
            return Task.CompletedTask;
        }
        Close(new ReturnRentalRequest
        {
            RentalId = _rental.RentalId,
            // Empty late_fee: the engine records its own late fees (the item's rule, at the time of the return).
            DepositRefunded = new Money { Cents = ScreenFormat.ToCents(deposit) },
            Notes = NotesText(),
            Lost = Lost.IsChecked == true,
        });
        return Task.CompletedTask;
    }

    /// <summary>Note recorded on the contract: « Endommagé » first when the item comes back damaged.</summary>
    private string NotesText()
    {
        string typed = (Notes.Text ?? string.Empty).Trim();
        if (Damaged.IsChecked != true) return typed;
        string damaged = L("Endommagé", "Damaged");
        return typed.Length == 0 ? damaged : $"{damaged} : {typed}";
    }
}
