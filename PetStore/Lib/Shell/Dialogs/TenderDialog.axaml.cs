using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>Amount received (and a card's authorisation number); null if the dialog is closed without taking payment.</summary>
[RequiresPermission("sales.process_payment")]
public partial class TenderDialog : PosDialog
{
    private readonly Money _due;

    /// <summary>Amount received and authorisation number (null if not typed).</summary>
    public sealed record Tender(Money Tendered, string? Reference);

    public TenderDialog(PosContext context, PaymentMethodInfo method, Money due) : base(context)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(due);
        _due = due;
        InitializeComponent();
        Title = Lang.PaymentMethod(method.Code, method.DisplayName);
        Due.Text = L("Reste dû : ", "Balance due: ") + Screen.Format.Money(due);
        AmountLabel.Text = L("Montant reçu", "Amount received");
        Amount.Text = Lang.AmountInput(due.Cents);
        // For cash, no authorisation number.
        ReferenceLabel.IsVisible = Reference.IsVisible = !method.IsCash;
        ReferenceLabel.Text = L("No d'autorisation (optionnel)", "Authorization no. (optional)");
        FirstField = Amount;
        SetFooter(L("Encaisser", "Take payment"), ConfirmAsync);
    }

    private Task ConfirmAsync()
    {
        if (!Lang.TryRead(Amount.Text, L("Montant reçu", "Amount received"), out decimal amount, out string? error))
        {
            Fail(error!, Amount);
        }
        else if (amount <= 0)
        {
            Fail(Screen.Refusals.Of("amount_invalid") ?? string.Empty, Amount);
        }
        else
        {
            Close(new Tender(new Money { Cents = ScreenFormat.ToCents(amount), CurrencyCode = _due.CurrencyCode },
                string.IsNullOrWhiteSpace(Reference.Text) ? null : Reference.Text));
        }
        return Task.CompletedTask;
    }
}
