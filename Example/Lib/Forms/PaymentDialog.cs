using SimplePetStore.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>
/// Payment of the sale: pick a method, type the amount handed over (the balance due is proposed), pay. Several payments
/// can share the sale. The balance, the cash rounding and the change due all come from the register. Once the sale is
/// paid, the register finalizes it and prints the receipt; this box closes and the cart shows the change due.
/// </summary>
[RequiresPermission("sales.process_payment")]
public sealed class PaymentDialog : Form
{
    private readonly StillDeepPost _post;
    private readonly ListBox _methods = new() { Dock = DockStyle.Left, Width = 200, DisplayMember = nameof(PaymentMethodInfo.DisplayName) };
    private readonly Label _due = new() { AutoSize = true };
    private readonly TextBox _amount = new() { Width = 120 };

    public PaymentDialog(StillDeepPost post)
    {
        _post = post;
        Text = Lang.T("Paiement", "Payment");
        Width = 520;
        Height = 320;
        StartPosition = FormStartPosition.CenterParent;
        Button pay = Ui.Button(Lang.T("Payer", "Pay"), OnPay);
        AcceptButton = pay;
        TableLayoutPanel right = new() { ColumnCount = 1, Dock = DockStyle.Fill, Padding = new Padding(12) };
        right.Controls.Add(_due);
        right.Controls.Add(new Label { Text = Lang.T("Montant reçu", "Amount received"), AutoSize = true });
        right.Controls.Add(_amount);
        right.Controls.Add(pay);
        right.Controls.Add(Ui.Button(Lang.T("Retour à la vente", "Back to the sale"), OnBack));
        Controls.Add(right);
        Controls.Add(_methods);
        _post.Sale.Changed += Render;
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await Ui.RunAsync(_post, null, async () =>
        {
            List<PaymentMethodInfo> methods = (await _post.Sale.PaymentMethodsAsync()).ToList();
            _methods.DataSource = methods;
            // The method already chosen on the cart stays selected; otherwise the first one is chosen on the cart.
            int chosen = methods.FindIndex(m => m.Code == _post.Sale.Current?.PaymentMethodCode);
            _methods.SelectedIndex = methods.Count == 0 ? -1 : Math.Max(chosen, 0);
            if (_methods.SelectedItem is PaymentMethodInfo first) await _post.Sale.SelectPaymentMethodAsync(first.Code);
        });
        _methods.SelectedIndexChanged += OnMethodPicked;
        Render();
    }

    /// <summary>The method is chosen on the cart right away: the register may change the balance (cash rounding), Render shows it.</summary>
    private async void OnMethodPicked(object? sender, EventArgs e)
    {
        if (_methods.SelectedItem is PaymentMethodInfo method) await Ui.RunAsync(_post, null, () => _post.Sale.SelectPaymentMethodAsync(method.Code));
    }

    /// <summary>Balance due of the cart; the sale paid, the box closes.</summary>
    private void Render()
    {
        if (_post.Sale.Current is not { } cart || !_post.Sale.InPayment)
        {
            DialogResult = DialogResult.OK;
            return;
        }
        _due.Text = Lang.T("Total : ", "Total: ") + _post.Format.Money(cart.GrandTotal) + Environment.NewLine
            + Lang.T("Déjà payé : ", "Already paid: ") + _post.Format.Money(cart.PaidTotal) + Environment.NewLine
            + Lang.T("Reste à payer : ", "Balance due: ") + _post.Format.Money(cart.RemainingDue);
        _amount.Text = ScreenFormat.ToDecimal(cart.RemainingDue?.Cents ?? 0).ToString("0.00", Lang.Culture);
    }

    private async void OnPay(object? sender, EventArgs e)
    {
        if (_post.Sale.Current is { ReadyToFinalize: true })
        {
            // Nothing left to pay (a sale at zero, or paid before a restart): the register only ends the sale.
            await Ui.RunAsync(_post, sender as Control, _post.Sale.FinalizeAsync);
            return;
        }
        if (_methods.SelectedItem is not PaymentMethodInfo method) return;
        if (!_post.Format.TryParseNumber(_amount.Text, out decimal amount) || amount <= 0)
        {
            Ui.Error(Lang.T($"« {_amount.Text} » n'est pas un montant valide.", $"\"{_amount.Text}\" is not a valid amount."));
            return;
        }
        await Ui.RunAsync(_post, sender as Control, () => _post.Sale.PayAsync(method.Code, new Money { Cents = ScreenFormat.ToCents(amount) }));
    }

    /// <summary>Back to the sale: the register removes the payments taken (or refuses, for example for a card payment).</summary>
    private async void OnBack(object? sender, EventArgs e)
    {
        if (_post.Sale.Current is { Payments.Count: > 0 }
            && !Ui.Confirm(Lang.T("Les paiements saisis seront retirés. Revenir à la vente ?", "The payments entered will be removed. Go back to the sale?")))
        {
            return;
        }
        await Ui.RunAsync(_post, sender as Control, _post.Sale.BackToSaleAsync);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _post.Sale.Changed -= Render;
        base.Dispose(disposing);
    }
}
