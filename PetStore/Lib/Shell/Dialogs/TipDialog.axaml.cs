using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>Tip typed; null if the dialog is closed without taking payment.</summary>
[RequiresPermission("sales.process_payment")]
public partial class TipDialog : PosDialog
{
    private readonly Money _due;

    public TipDialog(PosContext context, PaymentMethodInfo method, Money due) : base(context)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(due);
        _due = due;
        InitializeComponent();
        Title = L("Pourboire", "Tip");
        Due.Text = Lang.PaymentMethod(method.Code, method.DisplayName) + L(" : reste dû ", ": balance due ") + Screen.Format.Money(due);
        TipLabel.Text = L("Pourboire", "Tip");
        FirstField = Tip;
        SetFooter(L("Ajouter et encaisser", "Add tip and pay"), ConfirmAsync);
    }

    private Task ConfirmAsync()
    {
        if (!Lang.TryRead(Tip.Text, L("Pourboire", "Tip"), out decimal amount, out string? error))
        {
            Fail(error!, Tip);
        }
        else if (amount <= 0)
        {
            Fail(Screen.Refusals.Of("amount_invalid") ?? string.Empty, Tip);
        }
        else
        {
            Close(new Money { Cents = ScreenFormat.ToCents(amount), CurrencyCode = _due.CurrencyCode });
        }
        return Task.CompletedTask;
    }
}
