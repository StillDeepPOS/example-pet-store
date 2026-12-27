using Google.Protobuf.Collections;
using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// A host's sale on the contract: the current cart (its <c>cart_id</c> and the last state the post returned), the paid sale
/// or the reservation just sent, and what checkout reads from the post (payment methods, miscellaneous item, printing).
/// One per desktop post: the process keeps the sale from one screen to the next. The cart is created by the first gesture
/// that needs it; its events keep it up to date even with the screen hidden. An extension's question goes through
/// <see cref="Ask"/> and the gesture is replayed with the answer. No rule: every amount, state and refusal comes from the contract.
/// </summary>
public sealed class SaleCart : IAsyncDisposable
{
    /// <summary>What changes the cart, or says it is gone, without a screen gesture having returned it.</summary>
    private static readonly Event.PayloadOneofCase[] Followed =
    [
        Event.PayloadOneofCase.CartItemAdded, Event.PayloadOneofCase.CartItemRemoved, Event.PayloadOneofCase.CartUpdated,
        Event.PayloadOneofCase.CartMemberAttached, Event.PayloadOneofCase.CartCardAttached, Event.PayloadOneofCase.CartLocationAttached,
        Event.PayloadOneofCase.PaymentMethodChanged, Event.PayloadOneofCase.PaymentCompleted, Event.PayloadOneofCase.SaleAbandoned,
        Event.PayloadOneofCase.TransactionFinalized, Event.PayloadOneofCase.ReservationSaved, Event.PayloadOneofCase.Notice,
        Event.PayloadOneofCase.OfflineCopyRefreshed,
    ];

    /// <summary>The post's notice on the fate of a sale whose answer was lost, or of a paid sale found again: the cart is read again.</summary>
    private static readonly HashSet<string> Settled = new(StringComparer.Ordinal) { "sale_recorded", "sale_not_recorded", "paid_sale_found" };

    /// <summary><c>RepriceLine</c> refusals that concern only the line: the other lines behind are repriced anyway.</summary>
    private static readonly HashSet<string> LineRefusals = new(StringComparer.Ordinal) { "line_price_not_catalog", "product_inactive", "product_not_found", "line_not_found" };

    private readonly PostScreen _screen;
    private readonly IDisposable _events;
    private readonly IDisposable _resumed;
    private Cart? _cart;
    private PostConfig? _config;
    private PrintingSettings? _printing;

    /// <summary>Opening of the current cart: two close gestures (a scan, a tile) open only one sale.</summary>
    private Task<string?>? _creating;

    /// <summary>Payment sent without an answer yet: the same payment tried again keeps its key, the post then takes it only once.</summary>
    private ProcessPaymentRequest? _unansweredPayment;

    /// <summary>Closing sent without an answer yet: it goes again as it was, key and answers included.</summary>
    private FinalizeRequest? _unansweredClosing;

    private SaleCart(PostScreen screen, bool autoFinalize)
    {
        _screen = screen;
        AutoFinalize = autoFinalize;
        _events = screen.Events.Listen(OnEventAsync, Followed);
        _resumed = screen.Events.OnResumed(RefreshAsync);
    }

    /// <summary>
    /// The host's sale on the contract of <paramref name="screen"/>, tracked from now on by its events; no cart until the first
    /// gesture. To release with the host, before the screen.
    /// </summary>
    public static SaleCart Open(PostScreen screen, bool autoFinalize)
    {
        ArgumentNullException.ThrowIfNull(screen);
        return new SaleCart(screen, autoFinalize);
    }

    public PostScreen Screen => _screen;

    /// <summary>The paid sale finalizes itself (host setting, <c>finalize_when_paid</c>).</summary>
    public bool AutoFinalize { get; }

    /// <summary>Last cart state returned by the post; null without a current sale.</summary>
    public Cart? Current => _cart;

    public string CartId => _cart?.CartId ?? string.Empty;

    public bool HasCart => _cart is not null;

    public bool HasLines => _cart is { Lines.Count: > 0 };

    /// <summary>The cart is taking its payments (<c>CART_STATUS_PAYMENT_PENDING</c>).</summary>
    public bool InPayment => _cart?.Status == CartStatus.PaymentPending;

    /// <summary>Paid sale shown until the next one (reprint, gift receipt, merchant copy); null otherwise.</summary>
    public Transaction? LastSale { get; private set; }

    /// <summary>Cart of the last paid sale, as it was at payment (lines and extension data); null otherwise.</summary>
    public Cart? LastSoldCart { get; private set; }

    /// <summary>Sale whose simulated contract is already shown: several sale views (Sale, Adoption, Rentals) follow the
    /// same cart, only one shows it.</summary>
    private string? _contractShown;

    /// <summary>True only once per sale: the view that gets it shows the contract.</summary>
    public bool ClaimContract(string transactionId)
    {
        if (transactionId.Length == 0 || transactionId == _contractShown) return false;
        _contractShown = transactionId;
        return true;
    }

    /// <summary>Reservation just recorded, shown until the next sale; null otherwise.</summary>
    public SaleReserved? LastReservation { get; private set; }

    /// <summary>Checkout is on screen: payments under way, or a sale or reservation just sent.</summary>
    public bool Paying => InPayment || LastSale is not null || LastReservation is not null;

    /// <summary>Answers an extension's question (choice, confirmation, signature); null = the screen gives up.</summary>
    public Func<Interaction, Task<string?>> Ask { get; set; } = static _ => Task.FromResult<string?>(null);

    /// <summary>The cart, the paid sale or the reservation changed.</summary>
    public event Action? Changed;

    /// <summary>Notices of an extension or of the post returned by a gesture (not pushed by the events).</summary>
    public event Action<Notice>? Noticed;

    /// <summary>
    /// Takes the state returned by the post. Another cart replaces this one (resumed sale, new sale) and the paid sale is
    /// cleared; for the same cart, an older state arriving late (event) is ignored.
    /// </summary>
    public void Show(Cart? cart)
    {
        if (cart is null || cart.CartId.Length == 0)
        {
            return;
        }
        if (_cart is { } current && current.CartId == cart.CartId)
        {
            if (current.UpdatedAt is { } known && cart.UpdatedAt is { } given && given.CompareTo(known) < 0)
            {
                return;
            }
        }
        else
        {
            LastSale = null;
            LastSoldCart = null;
            LastReservation = null;
        }
        _cart = cart;
        Changed?.Invoke();
    }

    /// <summary>The cart is gone (finalized, cancelled, parked, abandoned by the post).</summary>
    public void Forget()
    {
        if (_cart is null)
        {
            return;
        }
        _cart = null;
        Changed?.Invoke();
    }

    /// <summary>New sale: the paid sale or the reservation shown is cleared.</summary>
    public void StartNew()
    {
        if (LastSale is null && LastReservation is null)
        {
            return;
        }
        LastSale = null;
        LastSoldCart = null;
        LastReservation = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// The sale's cart, created by the post at the first gesture (<c>CreateCart</c> rules: shift, hours, barred post). Null
    /// when the employee gives up on an extension's question at the opening of the sale.
    /// </summary>
    public async Task<string?> EnsureAsync()
    {
        if (_cart is { } current)
        {
            return current.CartId;
        }
        _creating ??= CreateAsync();
        try
        {
            return await _creating.ConfigureAwait(true);
        }
        finally
        {
            _creating = null;
        }
    }

    private async Task<string?> CreateAsync()
    {
        MapField<string, string> answers = [];
        CartResponse? created = await AnsweredAsync(answers,
            () => _screen.Client.Sales.CreateCartAsync(new CreateCartRequest { Answers = { answers } }).ResponseAsync,
            r => r.Question, r => r.Cart, r => r.Notices).ConfigureAwait(true);
        return created?.Cart?.CartId is { Length: > 0 } id ? id : null;
    }

    /// <summary>
    /// A cart gesture, replayed with the answers while an extension asks a question. <paramref name="create"/>: the cart is
    /// created when needed, and a cart gone in the meantime (abandoned, shift closed or changed) leaves a new one for the same
    /// gesture. Null when the screen gives up on a question (nothing changes).
    /// </summary>
    public async Task<CartResponse?> ChangeAsync(Func<string, MapField<string, string>, Task<CartResponse>> gesture, bool create = false)
    {
        ArgumentNullException.ThrowIfNull(gesture);
        string? cartId = create ? await EnsureAsync().ConfigureAwait(true) : CartId;
        if (cartId is null)
        {
            return null;
        }
        MapField<string, string> answers = [];
        try
        {
            return await AnsweredAsync(answers, () => gesture(cartId, answers), r => r.Question, r => r.Cart, r => r.Notices).ConfigureAwait(true);
        }
        catch (RpcException ex) when (create)
        {
            if (!await GoneAsync(ex).ConfigureAwait(true))
            {
                throw;
            }
            Forget();
            cartId = await EnsureAsync().ConfigureAwait(true);
            return cartId is null
                ? null
                : await AnsweredAsync(answers, () => gesture(cartId, answers), r => r.Question, r => r.Cart, r => r.Notices).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Payment: <paramref name="request"/> without cart or key, they are set here. The same payment tried again after a lost answer
    /// keeps its key: the post returns the payment already taken instead of taking it twice.
    /// The paid sale is finalized in the same call when the host wants it; otherwise, or when the end did not happen (question,
    /// refusal), <see cref="FinalizeAsync"/> takes it over.
    /// </summary>
    public async Task<PaymentResponse?> PayAsync(ProcessPaymentRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.CartId = CartId;
        request.FinalizeWhenPaid = AutoFinalize;
        request.IdempotencyKey = _unansweredPayment?.IdempotencyKey ?? string.Empty;
        if (!request.Equals(_unansweredPayment))
        {
            request.IdempotencyKey = Guid.NewGuid().ToString("D");
            _unansweredPayment = request.Clone();
        }
        PaymentResponse? paid;
        try
        {
            paid = await AnsweredAsync(request.Answers,
                () => _screen.Client.Sales.ProcessPaymentAsync(request).ResponseAsync,
                r => r.Question, r => r.Transaction is null ? r.Cart : null, r => r.Notices).ConfigureAwait(true);
        }
        catch (RpcException ex) when (!Refusal.Of(ex).LinkDown)
        {
            _unansweredPayment = null;
            throw;
        }
        _unansweredPayment = null;
        if (paid?.Transaction is { } sale)
        {
            Sold(sale);
        }
        else if (paid?.Payment is not null && AutoFinalize && _cart is { ReadyToFinalize: true })
        {
            await FinalizeAsync().ConfigureAwait(true);
        }
        return paid;
    }

    /// <summary>
    /// Finishes the paid sale. Lost answer (<c>sale_unconfirmed</c>): the sale's fate is read from the post; recorded, it is
    /// returned as if the answer had arrived, otherwise the cart is read again and the refusal goes up.
    /// </summary>
    public async Task<Transaction?> FinalizeAsync()
    {
        FinalizeRequest request = _unansweredClosing is { } lost && lost.CartId == CartId
            ? lost
            : new FinalizeRequest { CartId = CartId, IdempotencyKey = Guid.NewGuid().ToString("D") };
        _unansweredClosing = request;
        TransactionResponse? closed;
        try
        {
            closed = await AnsweredAsync(request.Answers,
                () => _screen.Client.Sales.FinalizeTransactionAsync(request).ResponseAsync,
                r => r.Question, r => r.Transaction is null ? r.Cart : null, r => r.Notices).ConfigureAwait(true);
        }
        catch (RpcException ex) when (!Refusal.Of(ex).LinkDown)
        {
            _unansweredClosing = null;
            if (Refusal.Of(ex).Code == "sale_unconfirmed" && await SettleAsync().ConfigureAwait(true) is { } recorded)
            {
                return recorded;
            }
            throw;
        }
        _unansweredClosing = null;
        if (closed?.Transaction is not { } sale)
        {
            return null;
        }
        Sold(sale);
        return sale;
    }

    /// <summary>The sale becomes a reservation of the customer, or of the occupant of <paramref name="locationProductId"/>.</summary>
    public async Task<ReserveCartResponse?> ReserveAsync(string? locationProductId)
    {
        ReserveCartRequest request = new() { CartId = CartId, LocationProductId = locationProductId ?? string.Empty };
        ReserveCartResponse? reserved = await AnsweredAsync(request.Answers,
            () => _screen.Client.Sales.ReserveCartAsync(request).ResponseAsync,
            r => r.Question, r => r.Reservation is null ? r.Cart : null, r => r.Notices).ConfigureAwait(true);
        if (reserved?.Reservation is { } reservation)
        {
            _cart = null;
            LastSale = null;
            LastSoldCart = null;
            LastReservation = new SaleReserved(reservation.Number, reservation.BalanceDue, reserved.ChangeDue, reservation.TransactionId);
            Changed?.Invoke();
        }
        return reserved;
    }

    /// <summary>Cancels the sale (an extension may ask why); the answer tells whether it is gone, otherwise why not.</summary>
    public async Task<SaleCancelResponse?> CancelAsync()
    {
        GetCartRequest request = new() { CartId = CartId };
        SaleCancelResponse? cancelled = await AnsweredAsync(request.Answers,
            () => _screen.Client.Sales.CancelSaleAsync(request).ResponseAsync,
            r => r.Question, _ => null, r => r.Notices).ConfigureAwait(true);
        if (cancelled is { Cancelled: true })
        {
            Forget();
        }
        return cancelled;
    }

    /// <summary>
    /// Parks the cart; the next sale starts empty. <paramref name="label"/>: name chosen by the screen (in its language); empty,
    /// the server takes the customer, otherwise the time in French.
    /// </summary>
    public async Task<SavedCart?> HoldAsync(string? label = null)
    {
        SaveCartRequest request = new() { CartId = CartId, Label = label ?? string.Empty };
        SaveCartResponse? saved = await AnsweredAsync(request.Answers,
            () => _screen.Client.Sales.SaveCartAsync(request).ResponseAsync,
            r => r.Question, _ => null, _ => []).ConfigureAwait(true);
        if (saved?.Saved is { } held)
        {
            Forget();
            return held;
        }
        return null;
    }

    /// <summary>Carts parked on this post.</summary>
    public async Task<RepeatedField<SavedCart>> ListHeldAsync()
    {
        PostConfig config = await ConfigAsync().ConfigureAwait(true);
        ListSavedCartsResponse held = await _screen.Client.Sales.ListSavedCartsAsync(new ListSavedCartsRequest { PostId = config.PostId }).ResponseAsync.ConfigureAwait(true);
        return held.Items;
    }

    /// <summary>Resumes a parked cart: it becomes the current sale.</summary>
    public Task<CartResponse?> ResumeHeldAsync(string cartId)
    {
        GetSavedCartRequest request = new() { CartId = cartId };
        return AnsweredAsync(request.Answers, () => _screen.Client.Sales.GetSavedCartAsync(request).ResponseAsync,
            r => r.Question, r => r.Cart, r => r.Notices);
    }

    /// <summary>Resumes an open reservation: it becomes the current sale, its reserved lines frozen.</summary>
    public async Task<CartResponse> ResumeReservationAsync(string transactionId)
    {
        CartResponse resumed = await _screen.Client.Sales.ResumeReservationAsync(new ResumeReservationRequest { TransactionId = transactionId }).ResponseAsync.ConfigureAwait(true);
        Told(resumed.Notices);
        Show(resumed.Cart);
        return resumed;
    }

    /// <summary>Reads the cart again: gone (finalized elsewhere, abandoned), it leaves the screen; frozen by a lost answer, its fate is read.</summary>
    public async Task RefreshAsync()
    {
        if (_cart is not { } current)
        {
            return;
        }
        try
        {
            CartResponse read = await _screen.Client.Sales.GetCartAsync(new GetCartRequest { CartId = current.CartId }).ResponseAsync.ConfigureAwait(true);
            if (!IsCurrent(current)) return;
            Show(read.Cart);
            if (read.Cart is { Unconfirmed: true })
            {
                await SettleAsync().ConfigureAwait(true);
            }
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            if (IsCurrent(current)) Forget();
        }
        catch (RpcException ex)
        {
            _screen.Report(ex);
        }
    }

    /// <summary>
    /// A price may have changed in the catalogue (copy read again with <c>prices_changed</c>, refusal <c>sale_price_mismatch</c>):
    /// the post compares the cart's lines with the catalogue (<c>compare_catalog</c>) and returns the compared cart
    /// (<c>lines_behind_catalog</c>, <c>catalog_price_changed</c>). Null without an item in the cart or if the read fails.
    /// </summary>
    public async Task<Cart?> CompareCatalogAsync()
    {
        if (_cart is not { Lines.Count: > 0 } current)
        {
            return null;
        }
        try
        {
            CartResponse read = await _screen.Client.Sales.GetCartAsync(new GetCartRequest { CartId = current.CartId, CompareCatalog = true }).ResponseAsync.ConfigureAwait(true);
            if (!IsCurrent(current)) return null;
            Show(read.Cart);
            return read.Cart;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            if (IsCurrent(current)) Forget();
            return null;
        }
        catch (RpcException ex)
        {
            _screen.Report(ex);
            return null;
        }
    }

    /// <summary>
    /// Brings back to the catalogue price every line the post says is behind: the cart is compared first
    /// (<see cref="CompareCatalogAsync"/>), then every <c>catalog_price_changed</c> line goes through
    /// <c>SalesService.RepriceLine</c> (current price; position, quantity, note, customer and discounts kept by the post), an
    /// extension's question replayed with its answer. A refusal specific to the line (typed or choice price, item removed or
    /// inactive, line gone) leaves it and moves to the next; any other refusal (checkout under way, unconfirmed sale) stops and
    /// goes up. Returns the number of lines repriced and the text of the first line refusal.
    /// </summary>
    public async Task<SaleRepriced> RepriceBehindAsync()
    {
        if (await CompareCatalogAsync().ConfigureAwait(true) is not { } compared)
        {
            return new SaleRepriced(0, null);
        }
        List<string> behind = [.. compared.Lines.Where(l => l.CatalogPriceChanged).Select(l => l.LineId)];
        int repriced = 0;
        string? refused = null;
        foreach (string lineId in behind)
        {
            try
            {
                CartResponse? done = await ChangeAsync((cartId, answers) => _screen.Client.Sales.RepriceLineAsync(
                    new SaleRepriceLineRequest { CartId = cartId, LineId = lineId, Answers = { answers } }).ResponseAsync).ConfigureAwait(true);
                if (done is null)
                {
                    // The employee gave up on an extension's question: the next lines wait for their next gesture.
                    break;
                }
                repriced++;
            }
            catch (RpcException ex) when (LineRefusals.Contains(Refusal.Of(ex).Code))
            {
                refused ??= _screen.Explain(ex);
            }
        }
        return new SaleRepriced(repriced, refused);
    }

    /// <summary>
    /// Screen reopened: the kept cart is read again; without a cart, the open sale of this shift on this post (resumed after a
    /// restart, paid sale found again) becomes the current sale again.
    /// </summary>
    public async Task RestoreAsync()
    {
        if (_cart is not null)
        {
            await RefreshAsync().ConfigureAwait(true);
            return;
        }
        string shift = _screen.State.Shift?.ShiftId ?? string.Empty;
        if (shift.Length == 0)
        {
            return;
        }
        if (await KeptPaidSaleAsync().ConfigureAwait(true) is { } kept)
        {
            if (_cart is null) Show(kept);
            return;
        }
        try
        {
            SaleOpenCartsResponse open = await _screen.Client.Sales.ListOpenCartsAsync(new SaleOpenCartsRequest()).ResponseAsync.ConfigureAwait(true);
            if (open.Carts.LastOrDefault(c => c.ShiftId == shift) is not { } found)
            {
                return;
            }
            CartResponse read = await _screen.Client.Sales.GetCartAsync(new GetCartRequest { CartId = found.CartId }).ResponseAsync.ConfigureAwait(true);
            if (_cart is not null) return;
            Show(read.Cart);
            if (read.Cart is { Unconfirmed: true })
            {
                await SettleAsync().ConfigureAwait(true);
            }
        }
        catch (RpcException ex)
        {
            _screen.Report(ex);
        }
    }

    /// <summary>
    /// A paid sale the post kept (crash, restart) and that the contract reopens at checkout (<c>ListKeptPaidSales</c>, the
    /// oldest): money is never thrown away. Null without a kept sale, or when the read fails (host's report): the next opening
    /// of the screen reads it again, and the post tells it again through the <c>paid_sale_found</c> notice when it reopens it.
    /// </summary>
    private async Task<Cart?> KeptPaidSaleAsync()
    {
        try
        {
            HistoryKeptSalesResponse kept = await _screen.Client.HistoryRecovery.ListKeptPaidSalesAsync(new HistoryKeptSalesRequest()).ResponseAsync.ConfigureAwait(true);
            if (kept.Sales.FirstOrDefault() is not { } sale)
            {
                return null;
            }
            CartResponse read = await _screen.Client.Sales.GetCartAsync(new GetCartRequest { CartId = sale.CartId }).ResponseAsync.ConfigureAwait(true);
            return read.Cart;
        }
        catch (RpcException ex)
        {
            _screen.Report(ex);
            return null;
        }
    }

    /// <summary>The screen gives up on the question asked: the sale no longer waits for it, nothing changes in the cart.</summary>
    public async Task DropQuestionAsync()
    {
        if (_cart is not { } current)
        {
            return;
        }
        try
        {
            CartResponse dropped = await _screen.Client.Sales.DropQuestionAsync(new GetCartRequest { CartId = current.CartId }).ResponseAsync.ConfigureAwait(true);
            Show(dropped.Cart);
        }
        catch (RpcException ex)
        {
            _screen.Report(ex);
        }
    }

    /// <summary>The post's settings (payment methods, miscellaneous item, id): read once, read again when the post's copy changes.</summary>
    public async Task<PostConfig> ConfigAsync()
        => _config ??= await _screen.Client.Config.GetPostConfigAsync(new GetPostConfigRequest()).ResponseAsync.ConfigureAwait(true);

    /// <summary>What the post prints (receipt, bill before payment): read once.</summary>
    public async Task<PrintingSettings> PrintingAsync()
        => _printing ??= await _screen.Client.Printing.GetPrintSettingsAsync(new PrintingSettingsRequest()).ResponseAsync.ConfigureAwait(true);

    /// <summary>Stops tracking the events; the cart stays at the post, like its sale.</summary>
    public ValueTask DisposeAsync()
    {
        _events.Dispose();
        _resumed.Dispose();
        return ValueTask.CompletedTask;
    }

    private void Sold(Transaction sale)
    {
        LastSoldCart = _cart;
        _cart = null;
        LastReservation = null;
        LastSale = sale;
        Changed?.Invoke();
    }

    /// <summary>
    /// Fate of a sale frozen by a lost answer (<c>HistoryRecoveryService.GetDocumentOutcome</c>): recorded, it becomes the paid
    /// sale; not recorded, the cart is read again; uncertain, it stays frozen.
    /// </summary>
    private async Task<Transaction?> SettleAsync()
    {
        if (_cart is not { } current)
        {
            return null;
        }
        HistoryDocumentOutcome outcome = await _screen.Client.HistoryRecovery
            .GetDocumentOutcomeAsync(new HistoryDocumentOutcomeRequest { DocumentId = current.CartId }).ResponseAsync.ConfigureAwait(true);
        if (outcome is { State: HistoryDocumentState.Recorded, Transaction: { } recorded })
        {
            if (IsCurrent(current)) Sold(recorded);
            return recorded;
        }
        if (outcome.State == HistoryDocumentState.NotRecorded)
        {
            try
            {
                CartResponse read = await _screen.Client.Sales.GetCartAsync(new GetCartRequest { CartId = current.CartId }).ResponseAsync.ConfigureAwait(true);
                if (IsCurrent(current)) Show(read.Cart);
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
            {
                if (IsCurrent(current)) Forget();
            }
        }
        return null;
    }

    /// <summary>The sale is still the one a read was asked for: finished or replaced meanwhile, the late answer changes nothing.</summary>
    private bool IsCurrent(Cart asked) => _cart?.CartId == asked.CartId;

    /// <summary>The gesture's cart no longer belongs to this shift: gone (not found) or from another shift.</summary>
    private async Task<bool> GoneAsync(RpcException ex)
    {
        if (Refusal.Of(ex).Code is "cart_other_shift" or "shift_closed")
        {
            return true;
        }
        if (ex.StatusCode != StatusCode.NotFound || _cart is not { } current)
        {
            return false;
        }
        try
        {
            await _screen.Client.Sales.GetCartAsync(new GetCartRequest { CartId = current.CartId }).ResponseAsync.ConfigureAwait(true);
            return false;
        }
        catch (RpcException read) when (read.StatusCode == StatusCode.NotFound)
        {
            return true;
        }
    }

    /// <summary>
    /// Call replayed while an extension asks a question: each answer is added to <paramref name="answers"/>, which the call
    /// reads. The returned cart becomes the screen's state, the notices go to <see cref="Noticed"/>.
    /// </summary>
    private async Task<T?> AnsweredAsync<T>(
        MapField<string, string> answers, Func<Task<T>> call, Func<T, Interaction?> question, Func<T, Cart?> cart, Func<T, RepeatedField<Notice>> notices)
        where T : class
    {
        while (true)
        {
            T response = await call().ConfigureAwait(true);
            Told(notices(response));
            Show(cart(response));
            if (question(response) is not { } asked)
            {
                return response;
            }
            string? value = await Ask(asked).ConfigureAwait(true);
            if (value is null)
            {
                await DropQuestionAsync().ConfigureAwait(true);
                return null;
            }
            answers[asked.Code] = value;
        }
    }

    private void Told(RepeatedField<Notice> notices)
    {
        foreach (Notice notice in notices)
        {
            Noticed?.Invoke(notice);
        }
    }

    private async Task OnEventAsync(Event received)
    {
        string mine = CartId;
        switch (received.PayloadCase)
        {
            case Event.PayloadOneofCase.CartItemAdded when received.CartItemAdded.CartId == mine:
                Show(received.CartItemAdded.Cart);
                break;
            case Event.PayloadOneofCase.CartItemRemoved when received.CartItemRemoved.CartId == mine:
                Show(received.CartItemRemoved.Cart);
                break;
            case Event.PayloadOneofCase.CartUpdated when received.CartUpdated.CartId == mine:
                Show(received.CartUpdated.Cart);
                break;
            case Event.PayloadOneofCase.CartMemberAttached when received.CartMemberAttached.CartId == mine:
                Show(received.CartMemberAttached.Cart);
                break;
            case Event.PayloadOneofCase.CartCardAttached when received.CartCardAttached.CartId == mine:
                Show(received.CartCardAttached.Cart);
                break;
            case Event.PayloadOneofCase.CartLocationAttached when received.CartLocationAttached.CartId == mine:
                Show(received.CartLocationAttached.Cart);
                break;
            case Event.PayloadOneofCase.PaymentMethodChanged when received.PaymentMethodChanged.CartId == mine:
                Show(received.PaymentMethodChanged.Cart);
                break;
            case Event.PayloadOneofCase.PaymentCompleted when received.PaymentCompleted.CartId == mine:
                await RefreshAsync().ConfigureAwait(true);
                break;
            case Event.PayloadOneofCase.SaleAbandoned when received.SaleAbandoned.CartId == mine:
                Forget();
                break;
            case Event.PayloadOneofCase.TransactionFinalized when mine.Length > 0 && received.TransactionFinalized.Transaction is { } done && done.CartId == mine:
                Sold(done);
                break;
            case Event.PayloadOneofCase.ReservationSaved when mine.Length > 0 && received.ReservationSaved.CartId == mine:
                _cart = null;
                LastSale = null;
                LastSoldCart = null;
                LastReservation = new SaleReserved(received.ReservationSaved.InvoiceNumber, received.ReservationSaved.BalanceDue, received.ReservationSaved.ChangeDue, received.ReservationSaved.TransactionId);
                Changed?.Invoke();
                break;
            case Event.PayloadOneofCase.Notice when Settled.Contains(received.Notice.Code) && received.Notice.CartId.Length > 0:
                await FollowNoticeAsync(received.Notice).ConfigureAwait(true);
                break;
            case Event.PayloadOneofCase.OfflineCopyRefreshed:
                _config = null;
                break;
        }
    }

    /// <summary>Frozen sale settled by the post, or paid sale found again: read again if it is ours, resumed if the screen has none.</summary>
    private async Task FollowNoticeAsync(NoticeEvent notice)
    {
        if (notice.CartId == CartId)
        {
            await RefreshAsync().ConfigureAwait(true);
        }
        else if (_cart is null && notice.Code == "paid_sale_found")
        {
            try
            {
                CartResponse found = await _screen.Client.Sales.GetCartAsync(new GetCartRequest { CartId = notice.CartId }).ResponseAsync.ConfigureAwait(true);
                if (_cart is null) Show(found.Cart);
            }
            catch (RpcException ex)
            {
                _screen.Report(ex);
            }
        }
    }
}

/// <summary>
/// Reservation just recorded: its RV number, its balance, the change given on today's payment and its id (receipt to
/// reprint).
/// </summary>
public sealed record SaleReserved(string Number, Money? BalanceDue, Money? ChangeDue, string TransactionId);

/// <summary>Lines brought back to the catalogue price by the post; <paramref name="Refused"/>: text of the first refusal of a line left, otherwise null.</summary>
public sealed record SaleRepriced(int Repriced, string? Refused);
