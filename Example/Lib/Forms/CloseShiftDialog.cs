using SimplePetStore.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>
/// Closing the shift with a blind count: the employee types what they counted for each method the register asks to count
/// (cash...), without seeing what was expected. The register adds up the total, closes the shift, prints its report, and
/// only then returns the expected amounts and the variances, shown in the list.
/// </summary>
[RequiresPermission("shift.close", OthersPermission = "shift.force_close")]
public sealed class CloseShiftDialog : Form
{
    private readonly StillDeepPost _post;
    private readonly TableLayoutPanel _count = new() { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(12) };
    private readonly List<(ShiftCountLine Line, TextBox Field)> _fields = [];
    private readonly Label _counted = new() { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(12, 0, 0, 0), MaximumSize = new Size(480, 0) };
    private int _typing;
    private readonly TextBox _notes = new() { Dock = DockStyle.Top, Multiline = true, Height = 50 };
    private readonly Label _notesLabel = new() { Text = Lang.T("Notes", "Notes"), AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(12, 6, 0, 0) };
    private readonly ListView _summary = Ui.List((Lang.T("Mode", "Method"), 160), (Lang.T("Attendu", "Expected"), 100), (Lang.T("Déclaré", "Declared"), 100), (Lang.T("Écart", "Variance"), 100));
    private readonly Button _close;
    private readonly Button _cancel = new() { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
    private ShiftClosing? _closing;

    public CloseShiftDialog(StillDeepPost post)
    {
        _post = post;
        Text = Lang.T("Fermer le quart", "Close the shift");
        Width = 520;
        Height = 460;
        StartPosition = FormStartPosition.CenterParent;
        _close = Ui.Button(Lang.T("Fermer le quart", "Close the shift"), OnClose);
        FlowLayoutPanel buttons = Ui.Row(_close, _cancel);
        buttons.Dock = DockStyle.Bottom;
        _summary.Visible = false;
        Controls.Add(_summary);
        Controls.Add(_notes);
        Controls.Add(_notesLabel);
        Controls.Add(_counted);
        Controls.Add(_count);
        Controls.Add(buttons);
    }

    /// <summary>One field per method to count; the other methods are settled by their terminal.</summary>
    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await Ui.RunAsync(_post, null, async () =>
        {
            ShiftClosing closing = await _post.Shift.PrepareCloseAsync();
            // A coworker's shift asks for one more right, before its amounts are shown.
            if (!_post.Employees.CanView(typeof(CloseShiftDialog), closing.Shift.UserId))
            {
                Ui.Error(Lang.T("Votre compte ne peut pas fermer le quart d'un collègue.", "Your account cannot close a coworker's shift."));
                Close();
                return;
            }
            _closing = closing;
            foreach (ShiftCountLine line in _closing.Lines)
            {
                _count.Controls.Add(new Label { Text = line.PaymentMethodDisplayName, AutoSize = true, Padding = new Padding(0, 6, 12, 0) });
                if (line.ToCount)
                {
                    TextBox field = new() { Width = 120 };
                    field.TextChanged += OnTyped;
                    _fields.Add((line, field));
                    _count.Controls.Add(field);
                }
                else
                {
                    _count.Controls.Add(new Label { Text = Lang.T("selon le terminal", "per the terminal"), AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
                }
            }
            ShowCounted(_closing.CountedTotal);
        });
    }

    /// <summary>The amounts typed so far, as the register reads them (a field not yet valid is left out).</summary>
    private List<DeclaredDeposit> Typed()
    {
        List<DeclaredDeposit> typed = [];
        foreach ((ShiftCountLine line, TextBox field) in _fields)
        {
            if (!_post.Format.TryParseNumber(field.Text, out decimal amount) || amount < 0) continue;
            typed.Add(new DeclaredDeposit { PaymentMethodCode = line.PaymentMethodCode, DeclaredAmount = new Money { Cents = ScreenFormat.ToCents(amount) } });
        }
        return typed;
    }

    /// <summary>Total counted, added up by the register as the employee types.</summary>
    private async void OnTyped(object? sender, EventArgs e)
    {
        int asked = ++_typing;
        try
        {
            Money? total = (await _post.Shift.PrepareCloseAsync(Typed())).CountedTotal;
            // Answers can arrive out of order: only the one for the latest keystroke is shown.
            if (asked == _typing) ShowCounted(total);
        }
        catch (Grpc.Core.RpcException)
        {
            // The total keeps its last value: the closing checks everything anyway.
        }
    }

    private void ShowCounted(Money? total) => _counted.Text = Lang.T("Total compté : ", "Total counted: ") + _post.Format.Money(total);

    private async void OnClose(object? sender, EventArgs e)
    {
        if (_closing is null) return;
        List<DeclaredDeposit> counted = Typed();
        if (counted.Count < _fields.Count)
        {
            Ui.Error(Lang.T("Entrez un montant valide pour chaque mode à compter.", "Enter a valid amount for each method to count."));
            return;
        }
        await Ui.RunAsync(_post, _close, async () =>
        {
            CloseShiftResponse closed = await _post.Shift.CloseAsync(_closing.Shift.ShiftId, counted, _notes.Text);
            ShowSummary(closed);
        });
    }

    /// <summary>The balance of the closed shift: expected, declared and variance per method, as the register returned them.</summary>
    private void ShowSummary(CloseShiftResponse closed)
    {
        _count.Visible = _notes.Visible = _notesLabel.Visible = _close.Visible = false;
        _summary.Visible = true;
        _cancel.Text = "OK";
        foreach (ShiftDeposit deposit in closed.Shift.Deposits.Where(d => d.DepositRequired))
        {
            _summary.Items.Add(new ListViewItem([deposit.PaymentMethodDisplayName, _post.Format.Money(deposit.ExpectedAmount),
                _post.Format.Money(deposit.DeclaredAmount), _post.Format.Money(deposit.Variance)]));
        }
        ShiftTotals totals = closed.Totals ?? new ShiftTotals();
        _counted.Text = Lang.T($"Quart {closed.Shift.Code} fermé. Ventes : {totals.SaleCount} ({_post.Format.Money(totals.SalesTotal)}). Écart total : {_post.Format.Money(totals.CountedVariance)}",
                $"Shift {closed.Shift.Code} closed. Sales: {totals.SaleCount} ({_post.Format.Money(totals.SalesTotal)}). Total variance: {_post.Format.Money(totals.CountedVariance)}")
            + (closed.ReportNotice.Length > 0 ? Environment.NewLine + closed.ReportNotice : string.Empty);
    }
}
