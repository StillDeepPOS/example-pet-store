using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Google.Protobuf.Collections;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Contracts.V1;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Checkout screen: cart summary, payments and finalization, all through the contract (<see cref="SaleCart"/>). A touch on
/// a method takes the balance; for cash, a touch on the bill received; « Autre montant » for a partial payment;
/// « Partager » for equal shares or an amount taken now (<c>ProcessPayment</c>, share or even_shares_left). The post
/// finalizes the paid sale by itself. The cart is not edited here; go back to the sale to change it. « Mettre en
/// réservation » keeps the sale for the customer without paying everything (<c>ReserveCart</c>). The sale keeps it alive
/// and shows it in its place.
/// </summary>
public partial class PaymentView : PosView
{
    /// <summary>A payment goes: the other methods wait (two touches never make two payments).</summary>
    private bool _busy;

    /// <summary>The cart changed while the screen was hidden: it is rebuilt when it becomes visible again, not before.</summary>
    private bool _dirty = true;

    /// <summary>Split in progress: equal shares left to pay (the share is read again from the post on the balance at each payment).</summary>
    private int _sharesLeft;
    private int _sharesTotal;

    /// <summary>Split in progress: open amount to take now, as one share.</summary>
    private Money? _freeShare;

    /// <summary>Methods offered at this post's checkout (<c>PostConfig.payment_methods</c>, <c>offered_at_checkout</c>).</summary>
    private List<PaymentMethodInfo> _methods = [];

    /// <summary>All the post's methods, to name a payment already taken.</summary>
    private RepeatedField<PaymentMethodInfo> _allMethods = [];

    /// <summary>Bills the customer most often hands over for the current share (<c>PreviewTender.cash_suggestions</c>).</summary>
    private RepeatedField<Money> _cashBills = [];

    /// <summary>Current equal share (<c>PreviewTender.even_share</c>); null outside a split.</summary>
    private Money? _evenShare;

    /// <summary>Largest number of equal shares the engine accepts.</summary>
    private int _maxShares;

    /// <summary>Rented location chosen to carry this sale's reservation; null without a location.</summary>
    private StayOccupiedLocation? _location;
    private string _locationCart = string.Empty;

    private int _rendered;
    private string? _message;
    private bool _error;
    private bool _active;
    private bool _visible;

    /// <summary>Thumbnail of each line, provided by the sale (item or animal photo); without it, text only.</summary>
    public Func<CartLine, Control>? LineArt { get; init; }

    /// <summary>Every call this screen makes to the POS core (PaymentView.Core.cs).</summary>
    private readonly PaymentCore _core;

    public PaymentView(PosContext context) : base(context)
    {
        _core = new PaymentCore(context.Screen, context.Cart);
        InitializeComponent();
        BackText.Text = L("Retour à la vente", "Back to the sale");
        Heading.Text = L("Encaissement", "Payment");
        HowText.Text = L("Touchez le mode : le solde est encaissé et la vente se finalise. Au comptant, touchez le billet reçu.",
            "Tap a payment method: the balance is paid and the sale completes. For cash, tap the bill received.");
        SplitButton.Content = L("Partager", "Split");
        ToolTip.SetTip(SplitButton, L("Payer en plusieurs parts : parts égales ou un montant maintenant", "Pay in several parts: equal parts or an amount now"));
        CancelSplitButton.Content = L("Annuler le partage", "Cancel the split");
        ClearButton.Content = L("Effacer les paiements", "Clear the payments");
        FinalizeButton.Content = L("Finaliser", "Complete");
        ToolTip.SetTip(ReserveButton, L("Le client paie plus tard : les paiements saisis restent sur la réservation, les articles sont mis de côté",
            "The customer pays later: payments entered stay on the reservation, the items are set aside"));
        ToolTip.SetTip(LocationButton, L("La réservation est portée par un emplacement loué (pension, enclos) : son occupant en devient le client",
            "The reservation is carried by a rented spot (boarding, pen): its occupant becomes the customer"));
        Cart.Changed += OnCartChanged;
        Cart.Noticed += OnNoticed;
        ListenContract(OnNoticeAsync, Event.PayloadOneofCase.Notice);
    }

    private Cart? Current => Cart.Current;

    /// <summary>The sale tab is displayed: the screen follows the post (methods read again at every return).</summary>
    public bool Active
    {
        get => _active;
        set
        {
            bool loaded = value && !_active;
            _active = value;
            if (loaded) _ = LoadAsync();
        }
    }

    /// <summary>Checkout is on screen, in place of the sale.</summary>
    public bool Visible
    {
        get => _visible;
        set
        {
            bool shown = value && !_visible;
            _visible = value;
            if (shown && _dirty) _ = RefreshAsync();
        }
    }

    private async Task LoadAsync()
    {
        await ReadPostAsync();
        await RenderWhenShownAsync();
    }

    /// <summary>The sale changed: the paid sale or the reservation ends the split, the shown screen is read again.</summary>
    private void OnCartChanged() => Dispatcher.UIThread.Post(async () =>
    {
        if (Cart.CartId.Length > 0 && Cart.CartId != _locationCart)
        {
            _locationCart = Cart.CartId;
            _location = null;
            // A new sale starts clean: the previous one's notice (print, change) stays with its receipt.
            _message = null;
        }
        if (Cart.LastSale is not null || Cart.LastReservation is not null) EndSplit();
        await RenderWhenShownAsync();
    });

    /// <summary>Notices returned by a gesture (extension), already in the post's language.</summary>
    private void OnNoticed(Notice notice) => Dispatcher.UIThread.Post(() =>
    {
        if (!Active) return;
        ShowMessage(notice.Message, notice.Level is NoticeLevel.Warning or NoticeLevel.Error);
    });

    /// <summary>
    /// The post's notices about this sale: those of shift gestures are told by the window, another cart does not concern
    /// checkout, except an after-sale notice (<c>document_id</c>, sold cart).
    /// </summary>
    private Task OnNoticeAsync(Event received)
    {
        if (!Active || Shell is { ShowsSale: false }) return Task.CompletedTask;
        NoticeEvent notice = received.Notice;
        if (MainShell.ShownByShell(notice.Code)) return Task.CompletedTask;
        if (notice.DocumentId.Length == 0 && notice.CartId.Length > 0 && Cart.CartId.Length > 0
            && !string.Equals(notice.CartId, Cart.CartId, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }
        ShowMessage(notice.Message, notice.Level is NoticeLevel.Warning or NoticeLevel.Error);
        return Task.CompletedTask;
    }

    /// <summary>The post's payment methods.</summary>
    private async Task ReadPostAsync()
    {
        try
        {
            PostConfig config = await Cart.ConfigAsync();
            _allMethods = config.PaymentMethods;
            _methods = [.. config.PaymentMethods.Where(m => m.OfferedAtCheckout)];
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
        }
    }

    private async Task RenderWhenShownAsync()
    {
        if (Visible) await RefreshAsync();
        else _dirty = true;
    }

    /// <summary>
    /// Reads again what checkout shows from the post: the equal share and the bills come from <c>PreviewTender</c>. A more
    /// recent re-read replaces the one arriving late.
    /// </summary>
    private async Task RefreshAsync()
    {
        int rendered = ++_rendered;
        Settle();
        Render();
        await PreviewAsync();
        if (rendered != _rendered) return;
        Settle();
        Render();
    }

    /// <summary>Current equal share and bills, under the selected method; nothing to pay: neither share nor bill.</summary>
    private async Task PreviewAsync()
    {
        Cart? cart = Current;
        if (cart is null || !Cart.InPayment)
        {
            _cashBills = [];
            _evenShare = null;
            return;
        }
        PreviewTenderRequest request = new() { CartId = cart.CartId };
        if (_freeShare is { Cents: > 0 } free) request.Share = free;
        else request.EvenSharesLeft = _sharesLeft;
        try
        {
            PreviewTenderResponse preview = await _core.PreviewTenderAsync(request);
            _maxShares = preview.MaxEvenShares;
            _evenShare = _sharesLeft > 0 ? preview.EvenShare : null;
            _cashBills = preview.CashSuggestions;
        }
        catch (RpcException ex)
        {
            _cashBills = [];
            Screen.Report(ex);
        }
    }

    /// <summary>The split ends once the sale is paid or settled.</summary>
    private void Settle()
    {
        _dirty = false;
        if (Cart.LastSale is not null || Cart.LastReservation is not null || Current is { ReadyToFinalize: true }) EndSplit();
    }

    /// <summary>The screen as the post's cart tells it.</summary>
    private void Render()
    {
        Cart? cart = Current;
        bool paid = cart is { ReadyToFinalize: true };
        CartReservation? reservation = cart?.Reservation;
        string? locationName = _location?.LocationName ?? (cart?.LocationName is { Length: > 0 } held ? held : null);
        Money? due = cart?.RemainingDue;
        Money? share = CurrentShare(due);
        bool open = Cart.HasLines && !paid && !_busy;

        CustomerText.Text = (cart?.MemberDisplayName is { Length: > 0 } name ? name : _location?.MemberDisplayName ?? cart?.LocationMemberDisplayName ?? string.Empty)
            + (reservation is null ? string.Empty : L("   Réservation ", "   Reservation ") + reservation.Number)
            + (locationName is null ? string.Empty : L("   Emplacement ", "   Spot ") + locationName);
        RenderLines(cart);
        RenderTotals(cart);

        DueCaption.Text = share is null ? L("Reste à payer", "Left to pay")
            : _freeShare is not null ? L("Montant à encaisser maintenant", "Amount to pay now")
            : string.Create(Lang.Culture, $"{L("Part", "Part")} {_sharesTotal - _sharesLeft + 1} {L("de", "of")} {_sharesTotal}");
        DueAmount.Text = Screen.Format.Money(share ?? due);
        DueAmount.Classes.Set("done", paid);
        HowText.IsVisible = !paid;
        LeftText.IsVisible = share is not null;
        LeftText.Text = L("Reste de la facture : ", "Left on the invoice: ") + Screen.Format.Money(due);
        SplitButton.IsVisible = share is null;
        SplitButton.IsEnabled = Cart.HasLines && !paid && !_busy;
        CancelSplitButton.IsVisible = share is not null;

        Payments.Children.Clear();
        foreach (Payment prior in reservation?.PriorPayments ?? [])
        {
            Payments.Children.Add(Row(L("Déjà payé - ", "Already paid - ") + MethodName(prior), Screen.Format.Money(prior.Amount)));
        }
        foreach (Payment tender in cart?.Payments ?? []) Payments.Children.Add(Row(MethodName(tender), Screen.Format.Money(tender.Amount)));
        ClearButton.IsVisible = cart is { Payments.Count: > 0 };

        Methods.Children.Clear();
        Money methodDue = share ?? due ?? new Money();
        foreach (PaymentMethodInfo method in _methods) Methods.Children.Add(Tender(method, methodDue, open));

        MessageBanner.IsVisible = _message is not null;
        MessageText.Text = _message;
        MessageBanner.Classes.Set("ok", !_error);
        // The paid sale finalizes itself; Finalize only serves to resume it (refusal, $0 sale, post without automatic finalization).
        FinalizeButton.IsVisible = !Cart.AutoFinalize || paid;
        FinalizeButton.IsEnabled = paid && !_busy;
        ReserveButton.IsVisible = Cart.HasLines;
        ReserveButton.IsEnabled = !_busy;
        ReserveButton.Content = reservation is null ? L("Mettre en réservation", "Reserve") : L("Remettre en réservation", "Reserve again");
        LocationButton.IsVisible = Cart.HasLines && reservation is null;
        LocationButton.IsEnabled = !_busy;
        LocationButton.Content = _location is null ? L("Emplacement loué…", "Rented spot…") : L("Emplacement : ", "Spot: ") + _location.LocationName;
    }

    private void RenderLines(Cart? cart)
    {
        Lines.Children.Clear();
        // Same names and same groups as the cart: « Adoption de Moka » under Adoption, the rest under Matériel.
        List<CartLine> lines = [.. cart?.Lines.Where(l => l.ParentLineId.Length == 0) ?? []];
        foreach ((string? group, CartLine line) in CartAdoptions.Grouped(lines, Lang))
        {
            if (group is not null) Lines.Children.Add(new TextBlock { Classes = { "group" }, Text = group });
            StackPanel item = new() { Margin = new Avalonia.Thickness(0, 8), Spacing = 2 };
            Grid top = Row(CartAdoptions.LineName(line, Lang), Screen.Format.Money(line.ShownSubtotal));
            foreach (TextBlock text in top.Children.OfType<TextBlock>()) text.FontWeight = Avalonia.Media.FontWeight.Bold;
            item.Children.Add(top);
            item.Children.Add(new TextBlock
            {
                Classes = { "muted" },
                Text = $"{Screen.Format.Quantity(line.Quantity, line.SaleUnit)} x {Screen.Format.Money(line.UnitPrice)}",
            });
            Grid withArt = new() { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
            if (LineArt?.Invoke(line) is { } art)
            {
                art.Margin = new Avalonia.Thickness(0, 8);
                withArt.Children.Add(art);
            }
            Grid.SetColumn(item, 1);
            withArt.Children.Add(item);
            Lines.Children.Add(new Border { Child = withArt, BorderBrush = (Avalonia.Media.IBrush?)this.FindResource(ActualThemeVariant, "LineBrush"), BorderThickness = new Avalonia.Thickness(0, 0, 0, 1) });
        }
    }

    private void RenderTotals(Cart? cart)
    {
        Totals.Children.Clear();
        Totals.RowDefinitions.Clear();
        AddTotal(L("Sous-total", "Subtotal"), Screen.Format.Money(cart?.Subtotal));
        if (cart?.DiscountTotal is { Cents: > 0 }) AddTotal(L("Rabais", "Discount"), "-" + Screen.Format.Money(cart.DiscountTotal));
        if (cart is { TaxTotals.Count: > 0 })
        {
            foreach (CartTaxTotal tax in cart.TaxTotals) AddTotal(TaxNames.Of(tax.TaxCode, Lang.Culture.Name), Screen.Format.Money(tax.Amount));
        }
        else
        {
            AddTotal(L("Taxes", "Taxes"), Screen.Format.Money(cart?.TaxTotal));
        }
        AddTotal(L("Total", "Total"), Screen.Format.Money(cart?.GrandTotal), grand: true);
    }

    private void AddTotal(string label, string amount, bool grand = false)
    {
        int row = Totals.RowDefinitions.Count;
        Totals.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        TextBlock name = new() { Text = label, Classes = { grand ? "strong" : "muted" }, VerticalAlignment = VerticalAlignment.Bottom };
        TextBlock value = new() { Text = amount, FontWeight = Avalonia.Media.FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Right };
        if (grand)
        {
            name.FontSize = 18;
            value.FontSize = 32;
            value.FontWeight = Avalonia.Media.FontWeight.ExtraBold;
            name.Margin = value.Margin = new Avalonia.Thickness(0, 8, 0, 0);
        }
        Grid.SetRow(name, row);
        Grid.SetRow(value, row);
        Grid.SetColumn(value, 1);
        Totals.Children.Add(name);
        Totals.Children.Add(value);
    }

    /// <summary>A row with the label on the left, the amount on the right.</summary>
    private static Grid Row(string label, string amount)
    {
        Grid row = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        row.Children.Add(new TextBlock { Text = label, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        TextBlock value = new() { Text = amount };
        Grid.SetColumn(value, 1);
        row.Children.Add(value);
        return row;
    }

    /// <summary>
    /// A payment method: its button takes the balance (« exact » for cash); below, the bills offered for cash, « Autre
    /// montant » and the tip for a card that takes one, when the shift's employee has their tip item.
    /// </summary>
    private Border Tender(PaymentMethodInfo method, Money due, bool open)
    {
        string name = Lang.PaymentMethod(method.Code, method.DisplayName);
        Button main = new() { Classes = { "main", method.IsCash ? "primary" : "action" }, Content = method.IsCash ? name + L(" exact", " (exact)") : name, IsEnabled = open };
        main.Click += async (_, _) => await PayAsync(method, null, null);
        WrapPanel more = new() { ItemSpacing = 6, LineSpacing = 6, Margin = new Avalonia.Thickness(0, 8, 0, 0) };
        if (OffersBills(method))
        {
            foreach (Money bill in _cashBills)
            {
                Button billButton = new() { Classes = { "action" }, Content = Screen.Format.Money(bill), IsEnabled = open };
                billButton.Click += async (_, _) => await PayAsync(method, bill, null);
                more.Children.Add(billButton);
            }
        }
        Button other = new() { Classes = { "action" }, Content = L("Autre montant", "Other amount"), IsEnabled = open };
        other.Click += async (_, _) => await OtherAmountAsync(method);
        more.Children.Add(other);
        if (method.TakesTip && Screen.State.Shift is { TakesTips: true })
        {
            Button tip = new() { Classes = { "action" }, Content = L("Pourboire", "Tip"), IsEnabled = open };
            tip.Click += async (_, _) => await TipAsync(method, due);
            more.Children.Add(tip);
        }
        // Bills take their own row; without any, the method fits on one and every method stays in sight on a small screen.
        Grid content = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 8 };
        if (OffersBills(method))
        {
            Grid.SetColumnSpan(main, 2);
            Grid.SetColumnSpan(more, 2);
            Grid.SetRow(more, 1);
        }
        else
        {
            Grid.SetColumn(more, 1);
            more.Margin = default;
            more.VerticalAlignment = VerticalAlignment.Center;
        }
        content.Children.Add(main);
        content.Children.Add(more);
        return new Border { Classes = { "tender" }, Child = content };
    }

    /// <summary>A method's name: the one the post gives the payment, otherwise the one in its list, otherwise its code.</summary>
    private string MethodName(Payment payment)
        => payment.MethodDisplayName is { Length: > 0 } shown ? shown
            : Lang.PaymentMethod(payment.MethodCode, _allMethods.FirstOrDefault(m => m.Code == payment.MethodCode)?.DisplayName);

    /// <summary>
    /// One-touch payment: the method is selected, the post takes the payment, then finalizes the sale when it is paid. During a
    /// split, the touch pays the current share; for cash, what exceeds the share is given back.
    /// </summary>
    private async Task PayAsync(PaymentMethodInfo method, Money? amount, string? reference, Money? tip = null)
    {
        if (_busy) return;
        bool sharing = _freeShare is not null || _sharesLeft > 0;
        _busy = true;
        _message = null;
        Render();
        try
        {
            await SelectAsync(method);
            ProcessPaymentRequest request = new() { MethodCode = method.Code, Amount = amount, Reference = reference ?? string.Empty, Tip = tip };
            if (_freeShare is { } free) request.Share = free;
            else if (_sharesLeft > 0) request.EvenSharesLeft = _sharesLeft;
            PaymentResponse? paid = await Cart.PayAsync(request);
            if (paid?.Payment is null) return;
            if (sharing) ShareTaken();
            if (paid.Transaction is null && Cart.LastSale is null && paid.ChangeDue is { Cents: > 0 } change)
            {
                ShowMessage(L($"Monnaie à rendre : {Screen.Format.Money(change)}", $"Change due: {Screen.Format.Money(change)}"), error: false);
            }
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
        }
        finally
        {
            _busy = false;
            await RefreshAsync();
        }
    }

    /// <summary>The method is selected on the cart before the payment: the balance is read under it (cash rounding set or removed).</summary>
    private async Task SelectAsync(PaymentMethodInfo method)
    {
        if (Current?.PaymentMethodCode == method.Code) return;
        await _core.SelectMethodAsync(method.Code);
    }

    /// <summary>Bills are offered under the selected cash method, or under cash while no method is selected.</summary>
    private bool OffersBills(PaymentMethodInfo method)
        => method.IsCash && Current?.PaymentMethodCode is { } chosen && (chosen.Length == 0 || chosen == method.Code);

    /// <summary>
    /// Card tip: the post adds it on the shift employee's item, then the card pays the balance, or the current share plus the
    /// tip during a split.
    /// </summary>
    private async Task TipAsync(PaymentMethodInfo method, Money due)
    {
        if (_busy) return;
        _message = null;
        string previous = Current?.PaymentMethodCode ?? string.Empty;
        try
        {
            // The balance is read under the card: a cash method chosen before would leave its rounding there.
            await SelectAsync(method);
            due = Current?.RemainingDue ?? due;
            await PreviewAsync();
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
            return;
        }
        if (await Context.ShowDialogAsync<Money>(new TipDialog(Context, method, CurrentShare(due) ?? due)) is not { } tip)
        {
            await RestoreMethodAsync(previous);
            return;
        }
        await PayAsync(method, null, null, tip);
    }

    /// <summary>Typed amount: the method is selected first, to show the cash-rounded balance; cancelled, the previous method comes back.</summary>
    private async Task OtherAmountAsync(PaymentMethodInfo method)
    {
        if (_busy) return;
        _message = null;
        Money shown;
        string previous = Current?.PaymentMethodCode ?? string.Empty;
        try
        {
            await SelectAsync(method);
            await PreviewAsync();
            Money due = Current?.RemainingDue ?? new Money();
            shown = CurrentShare(due) ?? due;
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
            return;
        }
        if (await Context.ShowDialogAsync<TenderDialog.Tender>(new TenderDialog(Context, method, shown)) is not { } tender)
        {
            await RestoreMethodAsync(previous);
            return;
        }
        await PayAsync(method, tender.Tendered, tender.Reference);
    }

    /// <summary>Choice abandoned: the previous method comes back, the cash rounding set by this choice goes with it.</summary>
    private async Task RestoreMethodAsync(string previous)
    {
        if (Current?.PaymentMethodCode == previous) return;
        await RunAsync(() => _core.RestoreMethodAsync(previous));
        await RefreshAsync();
    }

    private async void OnClearPayments(object? sender, RoutedEventArgs e)
    {
        EndSplit();
        await RunAsync(_core.ClearPaymentsAsync);
    }

    /// <summary>Splitting the balance: equal shares or an amount taken now; the methods then pay the current share.</summary>
    private async void OnSplit(object? sender, RoutedEventArgs e)
    {
        Money? due = Current?.RemainingDue;
        if (_busy || due is not { Cents: > 0 }) return;
        if (_maxShares == 0) await PreviewAsync();
        if (await Context.ShowDialogAsync<SplitDialog.Split>(new SplitDialog(Context, due, _maxShares)) is not { } split) return;
        _freeShare = split.Amount;
        _sharesTotal = split.Parts ?? 0;
        _sharesLeft = _sharesTotal;
        _message = null;
        await RefreshAsync();
    }

    private async void OnCancelSplit(object? sender, RoutedEventArgs e)
    {
        EndSplit();
        await RefreshAsync();
    }

    /// <summary>Share to pay now; null outside a split. An equal share is the one the engine returns on the balance, to the cent.</summary>
    private Money? CurrentShare(Money? due)
    {
        if (due is not { Cents: > 0 }) return null;
        if (_freeShare is { } free) return free.Cents < due.Cents ? free : due;
        return _sharesLeft > 0 ? _evenShare : null;
    }

    private void ShareTaken()
    {
        if (_freeShare is not null || --_sharesLeft <= 0) EndSplit();
    }

    private void EndSplit()
    {
        _freeShare = null;
        _sharesLeft = 0;
        _sharesTotal = 0;
        _evenShare = null;
    }

    /// <summary>Back to the sale: the cart comes back, payments removed after confirmation.</summary>
    private async void OnBack(object? sender, RoutedEventArgs e)
    {
        EndSplit();
        if (Current is { Payments.Count: > 0 } && Shell is { } shell
            && !await shell.ConfirmAsync(L("Retour à la vente", "Back to the sale"),
                L("Les paiements saisis seront retirés. Revenir à la vente ?", "The payments entered will be removed. Go back to the sale?"),
                L("Revenir à la vente", "Back to the sale"), L("Rester ici", "Stay here")))
        {
            return;
        }
        await RunAsync(_core.CancelPaymentAsync);
    }

    /// <summary>A checkout gesture: a refusal is told in the banner; a price refusal makes the sale's tiles be read again.</summary>
    private async Task RunAsync(Func<Task> action)
    {
        _message = null;
        try
        {
            await action();
        }
        catch (RpcException ex)
        {
            if (StoreItems.PricesStale(ex)) Shell?.Sale?.TilesStale();
            ShowMessage(Screen.Explain(ex), error: true);
        }
        Render();
    }

    private async void OnFinalize(object? sender, RoutedEventArgs e)
    {
        _message = null;
        if (_busy) return;
        _busy = true;
        try
        {
            await Cart.FinalizeAsync();
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
        }
        finally
        {
            _busy = false;
            await RefreshAsync();
        }
    }

    /// <summary>
    /// The sale becomes a reservation for the customer: no minimum payment, those already entered stay with it. Without a
    /// customer or a location, the screen first offers the rented locations: the chosen occupant becomes its customer.
    /// </summary>
    private async void OnReserve(object? sender, RoutedEventArgs e)
    {
        _message = null;
        if (_busy || Current is not { } cart) return;
        if (cart.Reservation is null && cart.MemberId.Length == 0 && _location is null && !await ChooseLocationAsync(required: true)) return;
        _busy = true;
        try
        {
            await Cart.ReserveAsync(cart.Reservation is null ? _location?.LocationId : null);
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
        }
        finally
        {
            _busy = false;
            await RefreshAsync();
        }
    }

    private async void OnLocation(object? sender, RoutedEventArgs e)
    {
        _message = null;
        if (_busy) return;
        await ChooseLocationAsync(required: false);
        Render();
    }

    /// <summary>
    /// Rented locations occupied right now: the chosen one carries the reservation, « Aucun » forgets it. False when nothing is
    /// chosen; the screen says why, and reminds that a customer is needed when the reservation expects one.
    /// </summary>
    private async Task<bool> ChooseLocationAsync(bool required)
    {
        string party = Screen.Refusals.Of("reservation_party_required") ?? string.Empty;
        IReadOnlyList<StayOccupiedLocation> occupied;
        try
        {
            occupied = await _core.OccupiedLocationsAsync();
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
            return false;
        }
        if (occupied.Count == 0)
        {
            ShowMessage(L("Aucun emplacement loué n'est occupé en ce moment.", "No rented spot is occupied right now.") + (required ? " " + party : string.Empty), error: true);
            return false;
        }
        if (await Context.ShowDialogAsync<LocationPickerDialog.Choice>(new LocationPickerDialog(Context, occupied, _location?.LocationId)) is not { } choice)
        {
            if (required) ShowMessage(party, error: true);
            return false;
        }
        _location = choice.Chosen;
        _locationCart = Cart.CartId;
        if (choice.Chosen is null && required) ShowMessage(party, error: true);
        return choice.Chosen is not null;
    }

    private void ShowMessage(string message, bool error)
    {
        _message = message;
        _error = error;
        MessageBanner.IsVisible = true;
        MessageText.Text = message;
        MessageBanner.Classes.Set("ok", !error);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Cart.Changed -= OnCartChanged;
            Cart.Noticed -= OnNoticed;
        }
        base.Dispose(disposing);
    }
}
