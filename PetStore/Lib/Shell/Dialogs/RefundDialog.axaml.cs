using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Refund of an invoice. By default the money comes back through the sale's methods, each at most what it received; the
/// clerk may give everything back through one of the methods the post offers. When the company credits a customer's
/// stored-value card (post's preview: <see cref="RefundCreditOffer"/>), the credit is the default choice and « Rendre
/// l'argent » is enabled only for an employee who has <c>sales.refund_other_method</c>. The amount to give back, its share
/// per method and the cash rounding are returned by the post at every change (<see cref="RefundDraft"/>); no amount is
/// computed here.
/// </summary>
[RequiresPermission("sales.refund")]
public partial class RefundDialog : PosDialog
{
    /// <summary>
    /// Refund chosen: lines and quantities (no quantity: all that remains of the line), payout method (empty: through the
    /// sale's methods), reason and return to stock.
    /// </summary>
    public sealed record RefundChoice(IReadOnlyList<RefundPick> Picks, string MethodCode, string Reason, bool ReturnToInventory, bool MoneyBack = false);

    /// <summary>Refundable line: its quantity field and the remainder offered (« Tout rendre » puts it back).</summary>
    private sealed record Line(TransactionLine Item, string Prefill, TextBox Field);

    private readonly RefundDraft _draft;
    private readonly List<Line> _lines = [];

    /// <summary>What the company does with the money when no method is named, read from the post's previews.</summary>
    private readonly RefundOfferWatch _watch = new();
    private readonly DispatcherTimer _previewTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly string _other;
    private bool _moneyBack;
    private string? _reason;

    private RefundDialog(PosContext context, RefundDraft draft) : base(context)
    {
        _draft = draft;
        _other = L("Autre", "Other");
        InitializeComponent();
        Title = L("Remboursement ", "Refund ") + draft.Sale.ReceiptNumber;
        string age = RefundCreditOffer.SaleAge(draft.Sale, Screen.Format, AgendaDays.UtcNow(Screen), English);
        SaleAge.Text = age + (draft.Sale.MemberDisplayName.Length > 0 ? " · " + draft.Sale.MemberDisplayName : string.Empty);
        SaleAge.IsVisible = age.Length > 0;
        AllButton.Content = L("Tout rendre", "Return all");
        NoneButton.Content = L("Rien", "None");
        BuildLines();

        TenderLabel.Text = L("Remise", "Refund to");
        RetryButton.Content = RefundCreditOffer.RetryLabel(English);
        MoneyBackTitle.Text = RefundCreditOffer.MoneyBackLabel(English);
        MoneyBackDetail.Text = RefundCreditOffer.MoneyBackChoiceDetail(English);
        MoneyBackChoice.IsEnabled = draft.Options.OtherMethodAllowed;
        ToStock.Content = L("Remettre les articles en stock", "Put the items back in stock");
        ReasonLabel.Text = L("Raison", "Reason");
        OtherReason.PlaceholderText = L("Raison du remboursement", "Reason for the refund");
        foreach (string reason in new[] { L("Défectueux", "Defective"), L("Erreur de caisse", "Register error"), L("Change d'avis", "Changed mind"), _other })
        {
            Button button = new() { Content = reason, Classes = { "action" } };
            button.Click += (_, _) => ChooseReason(reason);
            Reasons.Children.Add(button);
        }
        _previewTimer.Tick += async (_, _) =>
        {
            _previewTimer.Stop();
            await PreviewAsync();
        };
        Closed += (_, _) => _previewTimer.Stop();
        FirstField = _lines.FirstOrDefault()?.Field;
        SetFooter(L("Rembourser", "Refund"), ValidateAsync);
        ShowTender();
        _ = PreviewAsync();
    }

    /// <summary>Refund to send (<see cref="RefundDraft.RefundAsync"/>); null if the dialog is closed without refunding.</summary>
    public static Task<RefundChoice?> ShowAsync(PosContext context, RefundDraft draft)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(draft);
        return context.ShowDialogAsync<RefundChoice>(new RefundDialog(context, draft));
    }

    private bool English => Lang.IsEnglish;

    /// <summary>The company's known offer; null: the sale's methods, or still unknown.</summary>
    private RefundCreditOffer? Offer => _watch.Known ? _watch.Offer : null;

    /// <summary>The method sent: empty for the company's choice or the sale's methods; otherwise everything through this method.</summary>
    private string MethodCode => Offer is { Credits: true } || Method.SelectedIndex <= 0 ? string.Empty : _draft.Options.Methods[Method.SelectedIndex - 1].MethodCode;

    /// <summary>The company credits a card and the clerk gives the money back: through the sale's methods, split by the engine.</summary>
    private bool MoneyBack => Offer is { Credits: true } && _moneyBack;

    private string Reason => _reason == _other ? (OtherReason.Text ?? string.Empty).Trim() : _reason ?? string.Empty;

    // ---- Lines -----------------------------------------------------------------------------------------------------------

    /// <summary>One row per line that can still be returned: item, price, line paid, remainder, and the quantity to return.</summary>
    private void BuildLines()
    {
        LinesGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        string[] heads = [L("Article", "Item"), L("Prix", "Price"), L("Ligne payée", "Line paid"), L("Restant", "Remaining"), L("À rembourser", "To refund")];
        for (int column = 0; column < heads.Length; column++) Place(new TextBlock { Text = heads[column], Classes = { "label" }, Margin = default }, 0, column);
        foreach (TransactionLine item in _draft.Lines)
        {
            int row = LinesGrid.RowDefinitions.Count;
            LinesGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            string prefill = Screen.Format.QuantityInput(ScreenFormat.Units(item.RefundableQuantity));
            TextBox field = new() { Text = prefill };
            field.TextChanged += (_, _) => SchedulePreview();
            Place(new TextBlock { Text = item.ParentLineId.Length == 0 ? item.DisplayName : "   " + item.DisplayName, TextWrapping = Avalonia.Media.TextWrapping.Wrap, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }, row, 0);
            Place(new TextBlock { Text = Screen.Format.Money(item.UnitPrice), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }, row, 1);
            Place(new TextBlock { Text = Screen.Format.Money(item.LineTotal), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }, row, 2);
            Place(new TextBlock { Text = prefill, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }, row, 3);
            Place(field, row, 4);
            _lines.Add(new Line(item, prefill, field));
        }
    }

    private void Place(Control control, int row, int column)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        LinesGrid.Children.Add(control);
    }

    private void OnAll(object? sender, RoutedEventArgs e) => SetAll(rest: true);

    private void OnNone(object? sender, RoutedEventArgs e) => SetAll(rest: false);

    private void SetAll(bool rest)
    {
        foreach (Line line in _lines) line.Field.Text = rest ? line.Prefill : "0";
    }

    /// <summary>
    /// Quantities entered. The remainder left as is goes exact (no quantity): the line closes, with no leftover from display
    /// rounding.
    /// </summary>
    private bool TryPicks(out List<RefundPick> picks, bool report)
    {
        picks = [];
        foreach (Line line in _lines)
        {
            string text = (line.Field.Text ?? string.Empty).Trim();
            if (text == line.Prefill)
            {
                picks.Add(new RefundPick(line.Item.LineId, null));
                continue;
            }
            if (!Lang.TryParseQuantity(text, out decimal quantity) || quantity < 0)
            {
                if (report) Fail(L($"{line.Item.DisplayName} : « {text} » n'est pas une quantité valide.", $"{line.Item.DisplayName}: \"{text}\" is not a valid quantity (no thousands separator)."), line.Field);
                return false;
            }
            if (quantity > ScreenFormat.Units(line.Item.RefundableQuantity))
            {
                if (report) Fail(Screen.Refusals.Of("refund_quantity_exceeded") + " (" + line.Item.DisplayName + ")", line.Field);
                return false;
            }
            if (quantity > 0) picks.Add(new RefundPick(line.Item.LineId, quantity));
        }
        return true;
    }

    // ---- Payout ----------------------------------------------------------------------------------------------------------

    private void OnCredit(object? sender, RoutedEventArgs e) => ChooseMoneyBack(false);

    private void OnMoneyBack(object? sender, RoutedEventArgs e) => ChooseMoneyBack(true);

    private void ChooseMoneyBack(bool moneyBack)
    {
        if (moneyBack && !_draft.Options.OtherMethodAllowed) moneyBack = false;
        bool changed = _moneyBack != moneyBack;
        _moneyBack = moneyBack;
        ShowTender();
        if (changed) SchedulePreview();
    }

    private void OnMethodChanged(object? sender, SelectionChangedEventArgs e)
    {
        ShowTender();
        SchedulePreview();
    }

    private void OnToStock(object? sender, RoutedEventArgs e) => SchedulePreview();

    private void OnRetry(object? sender, RoutedEventArgs e) => SchedulePreview();

    /// <summary>
    /// The payout as the previews told it: unknown (nothing goes), card credit (give the money back separately), or the sale's
    /// methods and the post's other methods.
    /// </summary>
    private void ShowTender()
    {
        UnknownPanel.IsVisible = !_watch.Answered;
        UnknownText.Text = RefundCreditOffer.UnknownText(English) + " " + RefundCreditOffer.UnknownRefundReason(English);
        CreditPanel.IsVisible = _watch.Answered && Offer is { Credits: true };
        MethodPanel.IsVisible = _watch.Answered && Offer is not { Credits: true };
        if (Offer is { Credits: true } offer)
        {
            CreditTitle.Text = offer.CreditLabel(English);
            CreditDetail.Text = offer.CreditDetail(English, _draft.Sale.MemberDisplayName);
            CreditChoice.IsChecked = !_moneyBack;
            MoneyBackChoice.IsChecked = _moneyBack;
            CreditHint.Text = !_draft.Options.OtherMethodAllowed ? RefundCreditOffer.MoneyBackDenied(English)
                : _moneyBack ? RefundCreditOffer.MoneyBackDetail(English) : string.Empty;
            return;
        }
        if (Method.ItemCount == 0 || Method.Tag as bool? != _watch.Known)
        {
            int kept = Math.Max(0, Method.SelectedIndex);
            Method.ItemsSource = new[] { _watch.Known ? L("Modes de la vente (par défaut)", "Original payment methods (default)") : L("Choix du poste (par défaut)", "Register's choice (default)") }
                .Concat(_draft.Options.Methods.Select(m => Lang.PaymentMethod(m.MethodCode, m.DisplayName))).ToList();
            Method.Tag = _watch.Known;
            Method.SelectedIndex = kept;
        }
        MethodHint.Text = Method.SelectedIndex > 0
            ? L(RefundDraft.OtherMethodNotice, "All through this method: beyond what it received from the sale, it requires the \"Refund by another method\" permission (sales.refund_other_method).")
                + (_draft.Options.OtherMethodAllowed ? string.Empty : L(" Votre rôle ne l'a pas.", " Your role does not have it."))
            : Offer?.FallbackText(English) ?? string.Empty;
    }

    // ---- Post's preview --------------------------------------------------------------------------------------------------

    /// <summary>The preview goes 250 ms after the last change: continuous typing starts only one.</summary>
    private void SchedulePreview()
    {
        // A preview of the old choice still in flight is worth nothing, even before the new one goes.
        _watch.Invalidate();
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    /// <summary>
    /// What the refund would give back, without recording anything: the total, each method's share and the cash rounding, as
    /// the post returns them. An answer arriving after another input is ignored.
    /// </summary>
    private async Task PreviewAsync()
    {
        if (!TryPicks(out List<RefundPick> picks, report: false))
        {
            _watch.Invalidate();
            Total.Text = L("À rendre : -", "Refund due: -");
            Tenders.Text = string.Empty;
            return;
        }
        string method = MethodCode;
        bool back = MoneyBack;
        RefundOfferWatch.Ticket ticket = _watch.Begin(method, back, picks.Count > 0);
        HistoryRefundBreakdown? plan;
        RefundProbe probe;
        try
        {
            // Neither preview nor refusal: an extension asks a question first, confirmation will ask it.
            plan = await _draft.PreviewAsync(picks, method, ToStock.IsChecked == true, moneyBack: back);
            probe = plan is null ? new RefundProbe(RefundTerms.Asked) : new RefundProbe(RefundTerms.Known, plan);
        }
        catch (Grpc.Core.RpcException ex)
        {
            plan = null;
            probe = RefundProbe.Of(ex, Screen.Explain);
        }
        if (!_watch.Read(ticket, probe)) return;
        Note.Text = _watch.Note(English);
        Note.IsVisible = !string.IsNullOrEmpty(Note.Text);
        ShowTender();
        if (_watch.Credits && ticket.IsDefault)
        {
            Total.Text = plan is null ? L("À créditer : -", "To credit: -") : L($"À créditer : {Screen.Format.Money(plan.Total)}", $"To credit: {Screen.Format.Money(plan.Total)}");
            Tenders.Text = plan is null
                ? L("Aperçu indisponible : la confirmation dira pourquoi.", "Preview unavailable: confirming will say why.")
                : (RefundCreditOffer.Of(plan) is { Credits: true } named ? named : Offer!).CreditLabel(English);
            return;
        }
        Total.Text = plan is null ? L("À rendre : -", "Refund due: -") : L($"À rendre : {Screen.Format.Money(plan.Total)}", $"Refund due: {Screen.Format.Money(plan.Total)}");
        Tenders.Text = plan is null
            ? L("Les modes de la vente ne couvrent pas ce remboursement : choisissez un mode.", "The sale's payment methods do not cover this refund: choose a method.")
            : string.Join(L(" ; ", "; "), plan.Tenders.Select(t => $"{Lang.PaymentMethod(t.MethodCode, t.DisplayName)} {Screen.Format.Money(t.Amount)}"))
                + (plan.Rounding is { Cents: not 0 } rounding ? $" ({L("arrondi", "rounding")} {Screen.Format.Cents(-rounding.Cents)})" : string.Empty);
    }

    // ---- Reason and confirmation -----------------------------------------------------------------------------------------

    private void ChooseReason(string reason)
    {
        _reason = reason;
        foreach (Button button in Reasons.Children.OfType<Button>()) button.Classes.Set("selected", Equals(button.Content, reason));
        OtherReason.IsVisible = reason == _other;
        if (OtherReason.IsVisible) OtherReason.Focus();
    }

    private Task ValidateAsync()
    {
        if (!TryPicks(out List<RefundPick> picks, report: true)) return Task.CompletedTask;
        if (picks.Count == 0)
        {
            Fail(L("Choisissez au moins un article.", "Choose at least one item."));
        }
        else if (string.IsNullOrWhiteSpace(Reason))
        {
            if (_reason == _other) Fail(L("Tapez la raison.", "Type the reason."), OtherReason);
            else Fail(L("Touchez la raison du remboursement.", "Tap the reason for the refund."));
        }
        else if (!_watch.Answered)
        {
            Fail(RefundCreditOffer.UnknownRefundReason(English));
        }
        else
        {
            Close(new RefundChoice(picks, MethodCode, Reason, ToStock.IsChecked == true, MoneyBack));
        }
        return Task.CompletedTask;
    }
}
