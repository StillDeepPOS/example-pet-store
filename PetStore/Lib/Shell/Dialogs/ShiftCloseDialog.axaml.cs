using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Closing a shift, this post's or another one (<c>ShiftService</c>): the post returns the methods to count
/// (<c>PrepareCloseShift</c>), the employee counts blind (Enter moves to the next, live total returned by the post), the
/// dialog returns the amounts (<c>CloseShift</c>). The summary (expected, counted, variance per method) appears only
/// afterwards.
/// </summary>
[RequiresPermission("shift.close", OthersPermission = "shift.force_close")]
public partial class ShiftCloseDialog : PosDialog
{
    /// <summary>The total is asked again from the post when typing pauses.</summary>
    private static readonly TimeSpan CountPause = TimeSpan.FromMilliseconds(250);

    private readonly List<(ShiftCountLine Line, TextBox Field)> _inputs = [];
    private readonly string _closingKey = ContractIds.Text(Guid.CreateVersion7());
    private readonly string? _shiftId;
    private ShiftClosing? _closing;
    private int _countTurn;

    /// <summary>Every call this dialog makes to the POS core (ShiftCloseDialog.Core.cs).</summary>
    private readonly ShiftCloseCore _core;

    /// <param name="shiftId">Shift to close (contract id); null = this post's.</param>
    private ShiftCloseDialog(PosContext context, string? shiftId) : base(context)
    {
        _core = new ShiftCloseCore(context.Screen);
        _shiftId = shiftId;
        InitializeComponent();
        Title = L("Fermeture du quart", "Shift closing");
        MessageClose.Content = L("Fermer", "Close");
        SummaryClose.Content = L("Fermer", "Close");
        SignOutButton.Content = L("Se déconnecter", "Sign out");
        NotesLabel.Text = L("Notes", "Notes");
        Footer!.IsVisible = false;
        SetFooter(L("Fermer le quart", "Close shift"), CloseShiftAsync);
    }

    /// <summary>
    /// Counted close of this post's shift, or of the given shift (<paramref name="other"/>, another post). The sale in progress
    /// belongs to the post's shift: as long as it has lines, the shift does not close.
    /// </summary>
    public static async Task ShowAsync(PosContext context, string? other, Func<bool>? saleInProgress = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ShiftCloseDialog dialog = new(context, other);
        await dialog.LoadAsync(saleInProgress?.Invoke() == true);
        await context.ShowDialogAsync<bool>(dialog);
    }

    private bool ClosingThisPost => _shiftId is null || _shiftId == Screen.State.Shift?.ShiftId;

    private async Task LoadAsync(bool saleInProgress)
    {
        if (ClosingThisPost && saleInProgress)
        {
            ShowMessage(L("Une vente est en cours : terminez-la, mettez-la de côté ou annulez-la avant de fermer le quart.",
                "A sale is in progress: complete it, put it on hold or cancel it before closing the shift."));
            return;
        }
        try
        {
            _closing = await _core.PrepareAsync(_shiftId ?? string.Empty);
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex));
            return;
        }
        // A colleague's shift: the same decision as the dialog (shift.force_close), before showing its amounts.
        if (!SessionAccess.CanView(Screen.State, typeof(ShiftCloseDialog), _closing.Shift.UserId))
        {
            _closing = null;
            ShowMessage(L("Accès refusé : fermer le quart d'un collègue exige la permission de forcer la fermeture.",
                "Access denied: closing a coworker's shift requires the permission to force the closing."));
            return;
        }
        ShowCount(_closing);
    }

    private void ShowMessage(string message)
    {
        MessageText.Text = message;
        MessagePanel.IsVisible = true;
    }

    /// <summary>One row per method: an empty field for each method to count, « selon le terminal » for the others.</summary>
    private void ShowCount(ShiftClosing closing)
    {
        Shift shift = closing.Shift;
        ShiftText.Text = L($"Quart {shift.Code} de {shift.UserDisplayName}, ouvert {Screen.Format.DateTimeLabel(shift.OpenedAt)} ({shift.PostName})",
            $"Shift {shift.Code} of {shift.UserDisplayName}, opened {Screen.Format.DateTimeLabel(shift.OpenedAt)} ({shift.PostName})");
        AddRow(CountGrid, new TextBlock { Text = L("Mode", "Method"), Classes = { "strong" } }, new TextBlock { Text = L("Compte", "Count"), Classes = { "strong" } });
        foreach (ShiftCountLine line in closing.Lines)
        {
            Control count;
            if (line.ToCount)
            {
                // Blind count: neither a prefilled field nor the expected amount next to it, otherwise a shortage gets disguised.
                TextBox field = new() { TextAlignment = Avalonia.Media.TextAlignment.Right };
                field.TextChanged += async (_, _) => await RecountAsync();
                field.KeyDown += OnFieldKeyDown;
                _inputs.Add((line, field));
                count = field;
            }
            else
            {
                count = new TextBlock { Text = L("selon le terminal", "per the terminal"), Classes = { "muted" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            }
            AddRow(CountGrid, new TextBlock { Text = line.PaymentMethodDisplayName, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }, count);
        }
        ShowCounted(closing.CountedTotal);
        FirstField = _inputs.Count > 0 ? _inputs[0].Field : null;
        CountPanel.IsVisible = true;
        Footer!.IsVisible = true;
    }

    private static void AddRow(Grid grid, params Control[] cells)
    {
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (int column = 0; column < cells.Length; column++)
        {
            Grid.SetRow(cells[column], grid.RowDefinitions.Count - 1);
            Grid.SetColumn(cells[column], column);
            grid.Children.Add(cells[column]);
        }
    }

    private void ShowCounted(Money? counted) => CountedText.Text = L("Total compté : ", "Total counted: ") + Screen.Format.Money(counted);

    /// <summary>Enter moves to the next amount; on the last one, it lets the default button close the shift.</summary>
    private void OnFieldKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        int index = _inputs.FindIndex(i => ReferenceEquals(i.Field, sender));
        if (index < 0 || index >= _inputs.Count - 1) return;
        e.Handled = true;
        _inputs[index + 1].Field.Focus();
    }

    /// <summary>A method's typed amount, if it reads as on confirmation (positive number or zero); null otherwise.</summary>
    private DeclaredDeposit? Typed(ShiftCountLine line, TextBox field)
        => Screen.Format.TryParseNumber(field.Text ?? string.Empty, out decimal amount) && amount >= 0
            ? new DeclaredDeposit { PaymentMethodCode = line.PaymentMethodCode, DeclaredAmount = new Money { Cents = ScreenFormat.ToCents(amount) } }
            : null;

    /// <summary>
    /// Live counted total, added up by the post (<c>PrepareCloseShift</c> with the typed amounts); an amount not valid yet is
    /// not included. An answer from an outdated keystroke does not overwrite it.
    /// </summary>
    private async Task RecountAsync()
    {
        int turn = ++_countTurn;
        await Task.Delay(CountPause);
        if (turn != _countTurn || _closing is null) return;
        try
        {
            ShiftClosing counted = await _core.CountAsync(_closing.Shift.ShiftId, _inputs.Select(i => Typed(i.Line, i.Field)).OfType<DeclaredDeposit>());
            if (turn == _countTurn) ShowCounted(counted.CountedTotal);
        }
        catch (RpcException)
        {
            // Total not re-read: it keeps its last value, the close checks everything.
        }
    }

    private async Task CloseShiftAsync()
    {
        if (_closing is null) return;
        CloseShiftRequest request = new()
        {
            ShiftId = _closing.Shift.ShiftId,
            Notes = Notes.Text ?? string.Empty,
            IdempotencyKey = _closingKey,
            ClosedByUserId = Screen.State.User?.UserId ?? string.Empty,
        };
        foreach ((ShiftCountLine line, TextBox field) in _inputs)
        {
            string name = line.PaymentMethodDisplayName;
            if (string.IsNullOrWhiteSpace(field.Text))
            {
                Fail(L($"Entrez le montant compté pour {name}.", $"Enter the amount counted for {name}."), field);
                return;
            }
            if (Typed(line, field) is not { } declared)
            {
                Fail(L($"{name} : « {field.Text} » n'est pas un nombre valide.", $"{name}: \"{field.Text}\" is not a valid number."), field);
                return;
            }
            request.DeclaredDeposits.Add(declared);
        }
        try
        {
            CloseShiftResponse closed = await _core.CloseAsync(request);
            _countTurn++;
            ShowSummary(closed);
        }
        catch (RpcException ex)
        {
            Fail(Screen.Explain(ex));
        }
    }

    /// <summary>The closed shift's summary: expected, declared and variance per method, returned by the post.</summary>
    private void ShowSummary(CloseShiftResponse closed)
    {
        CountPanel.IsVisible = false;
        Footer!.IsVisible = false;
        ShiftTotals totals = closed.Totals ?? new ShiftTotals();
        ClosedTitle.Text = L($"Quart {closed.Shift.Code} fermé", $"Shift {closed.Shift.Code} closed");
        TotalsText.Text = $"{Lang.Count(totals.SaleCount)} {L("vente(s)", totals.SaleCount == 1 ? "sale" : "sales")} {Screen.Format.Money(totals.SalesTotal)}   "
            + $"{Lang.Count(totals.RefundCount)} {L("remboursement(s)", totals.RefundCount == 1 ? "refund" : "refunds")} {Screen.Format.Money(totals.RefundsTotal)}   "
            + $"{L("Taxes", "Taxes")} {Screen.Format.Money(totals.TaxTotal)}";
        AddRow(SummaryGrid, Header(L("Mode", "Method")), Header(L("Attendu", "Expected")), Header(L("Déclaré", "Declared")), Header(L("Écart", "Variance")));
        foreach (ShiftDeposit deposit in closed.Shift.Deposits.Where(d => d.DepositRequired))
        {
            TextBlock variance = new() { Text = Screen.Format.Money(deposit.Variance), TextAlignment = Avalonia.Media.TextAlignment.Right };
            if ((deposit.Variance?.Cents ?? 0) != 0) variance.Classes.Add("strong");
            AddRow(SummaryGrid, new TextBlock { Text = deposit.PaymentMethodDisplayName }, Amount(deposit.ExpectedAmount), Amount(deposit.DeclaredAmount), variance);
        }
        long total = totals.CountedVariance?.Cents ?? 0;
        VarianceText.Text = L("Écart total : ", "Total variance: ") + Screen.Format.Cents(total);
        VarianceBanner.Classes.Set(total == 0 ? "ok" : "warn", true);
        // What did not print, told like the register: even when the receipt printed.
        ReportText.Text = closed.ReportNotice;
        ReportBanner.IsVisible = closed.ReportNotice.Length > 0;
        SummaryPanel.IsVisible = true;
        SignOutButton.Focus();

        static TextBlock Header(string text) => new() { Text = text, Classes = { "strong" } };
        TextBlock Amount(Money? money) => new() { Text = Screen.Format.Money(money), TextAlignment = Avalonia.Media.TextAlignment.Right };
    }

    private async void OnSignOut(object? sender, RoutedEventArgs e)
    {
        try
        {
            await _core.SignOutAsync();
        }
        catch (RpcException ex)
        {
            SignOutText.Text = Screen.Explain(ex);
            SignOutBanner.IsVisible = true;
            return;
        }
        Close(true);
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close(false);
}
