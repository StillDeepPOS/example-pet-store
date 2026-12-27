using Google.Protobuf.Collections;
using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace SimplePetStore.Core;

/// <summary>
/// The sale in progress: one cart shared by every tab of the post (products, adoptions, grooming appointments).
/// <para>
/// Life of a sale: the first item creates the cart (<c>SalesService.CreateCart</c>); items, quantities and the customer
/// change it (<c>AddItem</c>, <c>UpdateQuantity</c>, <c>RemoveLine</c>, <c>AssociateMember</c>); <c>BeginPayment</c> freezes it;
/// <c>ProcessPayment</c> takes each payment and, once paid, finalizes the sale (receipt printed by the register).
/// </para>
/// <para>
/// Every answer of the register carries the whole cart, totals and taxes included: <see cref="Current"/> is that last
/// cart, never a total computed here. An extension (Pets...) may ask a question before it accepts a gesture
/// (<c>Interaction</c>): <see cref="Ask"/> shows it, then the same gesture is sent again with the answer.
/// </para>
/// </summary>
public sealed class Sale(StillDeepPost post) : IDisposable
{
    private IDisposable? _events;
    private string _shiftId = string.Empty;
    private Task<string?>? _creating;
    private Task? _recovery;
    private readonly HashSet<string> _ended = [];
    private (string Payment, string Key)? _uncertainPayment;
    private FinalizeRequest? _uncertainClosing;

    /// <summary>Last state of the cart returned by the register; null when no sale is in progress.</summary>
    public Cart? Current { get; private set; }

    /// <summary>The sale just paid, kept until the next sale starts (change due, receipt number, reprint).</summary>
    public Transaction? LastSale { get; private set; }

    /// <summary>The cart, or the sale just paid, changed: the screen redraws.</summary>
    public event Action? Changed;

    /// <summary>A message of the register or of an extension returned with a gesture (for example « Animal reserved »).</summary>
    public event Action<string>? Noticed;

    /// <summary>
    /// Shows a question of an extension and returns the value chosen (<c>InteractionChoice.Value</c>), or null when the
    /// employee gives up. The screen sets it once (a dialog).
    /// </summary>
    public Func<Interaction, Task<string?>> Ask { get; set; } = static _ => Task.FromResult<string?>(null);

    /// <summary>The cart takes its payments (after <see cref="BeginPaymentAsync"/>).</summary>
    public bool InPayment => Current?.Status == CartStatus.PaymentPending;

    /// <summary>
    /// Follows the cart through the register events (another tab or the register itself changed it), and takes back the
    /// open sale of this shift after a restart. Call once the shift is open.
    /// </summary>
    public Task StartAsync()
    {
        // Kept: a gesture made while the sale is being picked up waits for it, so it never opens a second cart.
        _recovery = RecoverAsync();
        return _recovery;
    }

    private async Task RecoverAsync()
    {
        _events ??= post.OnEvents(OnEventAsync,
            Event.PayloadOneofCase.CartItemAdded, Event.PayloadOneofCase.CartItemRemoved, Event.PayloadOneofCase.CartUpdated,
            Event.PayloadOneofCase.CartMemberAttached, Event.PayloadOneofCase.PaymentCompleted,
            Event.PayloadOneofCase.TransactionFinalized, Event.PayloadOneofCase.SaleAbandoned, Event.PayloadOneofCase.Notice);
        string shift = post.Session.Shift?.ShiftId ?? string.Empty;
        if (Current is not null && shift == _shiftId) return;
        // A new shift starts from an empty screen: a cart kept in memory belongs to the shift that was closed.
        _shiftId = shift;
        if (Current is not null || LastSale is not null)
        {
            Current = null;
            LastSale = null;
            Changed?.Invoke();
        }
        // A paid sale the post kept (crash, restart) comes first (HistoryRecovery.ListKeptPaidSales): its money is never lost.
        HistoryKeptSalesResponse kept = await post.Client.HistoryRecovery.ListKeptPaidSalesAsync(new HistoryKeptSalesRequest());
        if (kept.Sales.FirstOrDefault() is { } paid)
        {
            Show((await post.Client.Sales.GetCartAsync(new GetCartRequest { CartId = paid.CartId })).Cart);
            return;
        }
        SaleOpenCartsResponse open = await post.Client.Sales.ListOpenCartsAsync(new SaleOpenCartsRequest());
        if (open.Carts.LastOrDefault(c => c.ShiftId == shift) is { } found)
        {
            Show((await post.Client.Sales.GetCartAsync(new GetCartRequest { CartId = found.CartId })).Cart);
        }
    }

    // ---- Items --------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Adds one unit of a product (<c>SalesService.AddItem</c>); the cart is created on the first item. An open-price
    /// product (<c>PricingKind.Variable</c>) needs <paramref name="unitPrice"/>, typed by the employee: the register checks it.
    /// </summary>
    public Task AddProductAsync(string productId, Money? unitPrice = null)
        => ChangeAsync((cartId, answers) => post.Client.Sales.AddItemAsync(new AddItemRequest
        {
            CartId = cartId,
            ProductId = productId,
            Quantity = Units(1m),
            UnitPriceOverride = unitPrice,
            Answers = { answers },
        }).ResponseAsync, create: true);

    /// <summary>
    /// Chooses the payment method on the cart (<c>SalesService.SelectPaymentMethod</c>) as soon as the employee picks it:
    /// the balance due can change with it (cash rounding), so the amount proposed is read after. False when given up.
    /// </summary>
    public async Task<bool> SelectPaymentMethodAsync(string methodCode)
    {
        if (Current is not { } cart) return false;
        if (cart.PaymentMethodCode == methodCode) return true;
        // SelectPaymentMethodRequest carries no answers: the answers map is not sent.
        return await ChangeAsync((cartId, _) => post.Client.Sales.SelectPaymentMethodAsync(
            new SelectPaymentMethodRequest { CartId = cartId, MethodCode = methodCode }).ResponseAsync);
    }

    /// <summary>New quantity of a line (<c>SalesService.UpdateQuantity</c>); the register checks stock and integer units.</summary>
    public Task SetQuantityAsync(string lineId, decimal units)
        => ChangeAsync((cartId, answers) => post.Client.Sales.UpdateQuantityAsync(new UpdateQuantityRequest
        {
            CartId = cartId,
            LineId = lineId,
            NewQuantity = Units(units),
            Answers = { answers },
        }).ResponseAsync);

    /// <summary>Removes a line (<c>SalesService.RemoveLine</c>).</summary>
    public Task RemoveLineAsync(string lineId)
        => ChangeAsync((cartId, answers) => post.Client.Sales.RemoveLineAsync(new RemoveLineRequest
        {
            CartId = cartId,
            LineId = lineId,
            Answers = { answers },
        }).ResponseAsync);

    /// <summary>Customer of the sale (<c>SalesService.AssociateMember</c>); an adoption needs one.</summary>
    public Task SetCustomerAsync(string memberId)
        => ChangeAsync((cartId, answers) => post.Client.Sales.AssociateMemberAsync(new AssociateMemberRequest
        {
            CartId = cartId,
            MemberId = memberId,
            Answers = { answers },
        }).ResponseAsync, create: true);

    /// <summary>Takes back an open reservation as the sale (<c>SalesService.ResumeReservation</c>): its lines and deposit come with it.</summary>
    public async Task ResumeReservationAsync(string transactionId)
    {
        CartResponse resumed = await post.Client.Sales.ResumeReservationAsync(new ResumeReservationRequest { TransactionId = transactionId });
        foreach (Notice notice in resumed.Notices) Noticed?.Invoke(notice.Message);
        Show(resumed.Cart);
    }

    /// <summary>Cancels the sale (<c>SalesService.CancelSale</c>); the register refuses or refunds when payments were taken.</summary>
    public async Task CancelAsync()
    {
        if (Current is not { } cart) return;
        GetCartRequest request = new() { CartId = cart.CartId };
        SaleCancelResponse? cancelled = await AnsweredAsync(request.Answers,
            () => post.Client.Sales.CancelSaleAsync(request).ResponseAsync, r => r.Question, _ => null, r => r.Notices);
        if (cancelled is { Cancelled: true })
        {
            // Only that cart: a new sale started meanwhile (the event may have cleared this one first) stays.
            Forget(cart.CartId);
        }
        else if (cancelled is { Message.Length: > 0 })
        {
            Noticed?.Invoke(cancelled.Message);
        }
    }

    // ---- Payment ------------------------------------------------------------------------------------------------------

    /// <summary>Payment methods offered at checkout on this post (<c>ConfigService.GetPostConfig</c>).</summary>
    public async Task<IReadOnlyList<PaymentMethodInfo>> PaymentMethodsAsync()
    {
        PostConfig config = await post.Client.Config.GetPostConfigAsync(new GetPostConfigRequest());
        return [.. config.PaymentMethods.Where(m => m.OfferedAtCheckout).OrderBy(m => m.SortOrder)];
    }

    /// <summary>The cart goes to payment (<c>SalesService.BeginPayment</c>): its lines are frozen, an extension may ask a last question.</summary>
    public Task BeginPaymentAsync()
        => ChangeAsync((cartId, answers) => post.Client.Sales.BeginPaymentAsync(new BeginPaymentRequest
        {
            CartId = cartId,
            Answers = { answers },
        }).ResponseAsync);

    /// <summary>Back to the sale: the payments taken are removed (<c>SalesService.CancelPayment</c>).</summary>
    public Task BackToSaleAsync()
        => ChangeAsync((cartId, answers) => post.Client.Sales.CancelPaymentAsync(new GetCartRequest
        {
            CartId = cartId,
            Answers = { answers },
        }).ResponseAsync);

    /// <summary>
    /// Takes a payment (<c>SalesService.ProcessPayment</c>). The method is chosen on the cart first
    /// (<c>SelectPaymentMethod</c>): the balance due can change with it (cash rounding). When the sale is paid, the
    /// register finalizes it in the same call (<c>finalize_when_paid</c>) and prints the receipt; the answer then holds
    /// the <c>Transaction</c> and the change due.
    /// </summary>
    public async Task<PaymentResponse?> PayAsync(string methodCode, Money amount)
    {
        if (Current is not { } cart) return null;
        // The screen selects the method when it is picked (SelectPaymentMethodAsync) and proposes the balance after it.
        // Selected here only if that did not happen: the amount was then typed against the old balance, so stop there.
        if (cart.PaymentMethodCode != methodCode)
        {
            await SelectPaymentMethodAsync(methodCode);
            return null;
        }
        // One key per payment. When the answer of a payment was lost (link down), the same payment tried again keeps
        // its key: the register then returns the payment already taken instead of taking it twice.
        string payment = $"{cart.CartId}|{methodCode}|{amount.Cents}";
        if (_uncertainPayment?.Payment != payment) _uncertainPayment = (payment, Guid.NewGuid().ToString("D"));
        ProcessPaymentRequest request = new()
        {
            CartId = cart.CartId,
            MethodCode = methodCode,
            Amount = amount,
            IdempotencyKey = _uncertainPayment.Value.Key,
            FinalizeWhenPaid = true,
        };
        PaymentResponse? paid;
        try
        {
            paid = await AnsweredAsync(request.Answers,
                () => post.Client.Sales.ProcessPaymentAsync(request).ResponseAsync,
                r => r.Question, r => r.Transaction is null ? r.Cart : null, r => r.Notices);
        }
        catch (RpcException ex) when (!Refusal.Of(ex).LinkDown)
        {
            _uncertainPayment = null; // refused: nothing taken, the next try is a new payment
            throw;
        }
        _uncertainPayment = null;
        if (paid?.Transaction is { } sale) Sold(sale);
        else if (Current is { ReadyToFinalize: true }) await FinalizeAsync();
        return paid;
    }

    /// <summary>Ends a paid sale that did not finalize by itself (a question was pending) (<c>SalesService.FinalizeTransaction</c>).</summary>
    public async Task FinalizeAsync()
    {
        if (Current is not { } cart) return;
        // Same rule as a payment: a closing whose answer was lost goes again as it was, and the sale is recorded once.
        FinalizeRequest request = _uncertainClosing is { } lost && lost.CartId == cart.CartId
            ? lost
            : new FinalizeRequest { CartId = cart.CartId, IdempotencyKey = Guid.NewGuid().ToString("D") };
        _uncertainClosing = request;
        TransactionResponse? closed;
        try
        {
            closed = await AnsweredAsync(request.Answers,
                () => post.Client.Sales.FinalizeTransactionAsync(request).ResponseAsync,
                r => r.Question, r => r.Transaction is null ? r.Cart : null, r => r.Notices);
        }
        catch (RpcException ex) when (!Refusal.Of(ex).LinkDown)
        {
            _uncertainClosing = null;
            throw;
        }
        _uncertainClosing = null;
        if (closed?.Transaction is { } sale) Sold(sale);
    }

    /// <summary>Prints the receipt of the last sale again (<c>ReceiptService.EmitReceipt</c>).</summary>
    public async Task ReprintReceiptAsync()
    {
        if (LastSale is not { } sale) return;
        await post.Client.Receipt.EmitReceiptAsync(new EmitReceiptRequest { TransactionId = sale.TransactionId, Channel = ReceiptChannel.Printer });
    }

    /// <summary>
    /// What the register did with the receipt of the last sale, once its prints are done (<c>PrintingService.GetSalePrints</c>
    /// with <c>wait</c>, at most 2 minutes): <c>Sent</c> (passed to the printer), <c>NoPrinter</c> (no printer bound to the
    /// post, not a failure), anything else: not confirmed. The sale is recorded either way: printing never blocks it.
    /// </summary>
    public async Task<PrintingState> ReceiptStateAsync()
    {
        if (LastSale is not { } sale) return PrintingState.Unspecified;
        PrintingSalePrints prints = await post.Client.Printing.GetSalePrintsAsync(
            new PrintingSalePrintsRequest { TransactionId = sale.TransactionId, Wait = true }, deadline: DateTime.UtcNow.AddMinutes(2));
        return prints.State;
    }

    /// <summary>A new sale starts: the sale just paid leaves the screen.</summary>
    public void StartNew()
    {
        if (LastSale is null) return;
        LastSale = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// Records a question lets the employee search (<c>Interaction.search_document_type</c>, for example the customer's
    /// pets): read through <c>DocumentService.ListDocuments</c> and offered as choices.
    /// </summary>
    public async Task<IReadOnlyList<InteractionChoice>> SearchChoicesAsync(Interaction question, string text)
    {
        ArgumentNullException.ThrowIfNull(question);
        ListDocumentsResponse found = await post.Client.Document.ListDocumentsAsync(
            new ListDocumentsRequest { TypeCode = question.SearchDocumentType, Search = text, Limit = 50 });
        return [.. found.Documents.Select(d => new InteractionChoice { Value = d.DocumentId, Label = d.Label })];
    }

    // ---- Plumbing shared by every gesture ------------------------------------------------------------------------------

    /// <summary>
    /// Sends a gesture on the cart, again with each answer while an extension asks a question. With
    /// <paramref name="create"/>, the cart is created first when there is none. Used by <see cref="Adoption"/> and
    /// <see cref="Grooming"/> too: every change of the cart goes through here.
    /// </summary>
    internal async Task<bool> ChangeAsync(Func<string, MapField<string, string>, Task<CartResponse>> gesture, bool create = false)
    {
        if (_recovery is { IsCompleted: false } recovering)
        {
            try
            {
                await recovering;
            }
            catch (RpcException)
            {
                // Already shown by the screen that started it; the gesture goes on with what is known.
            }
        }
        string? cartId = Current?.CartId;
        if (cartId is null && create) cartId = await CreateCartAsync();
        if (cartId is null) return false;
        MapField<string, string> answers = [];
        return await AnsweredAsync(answers, () => gesture(cartId, answers), r => r.Question, r => r.Cart, r => r.Notices) is not null;
    }

    /// <summary>
    /// One cart creation at a time: two quick gestures on an empty sale (a click, then a double-click) share the same
    /// new cart instead of opening two.
    /// </summary>
    private Task<string?> CreateCartAsync()
    {
        if (_creating is { } pending) return pending;
        Task<string?> created = CreateCartOnceAsync();
        _creating = created;
        return AwaitCreationAsync(created);
    }

    private async Task<string?> AwaitCreationAsync(Task<string?> created)
    {
        try
        {
            return await created;
        }
        finally
        {
            if (_creating == created) _creating = null;
        }
    }

    private async Task<string?> CreateCartOnceAsync()
    {
        MapField<string, string> answers = [];
        CartResponse? created = await AnsweredAsync(answers,
            () => post.Client.Sales.CreateCartAsync(new CreateCartRequest { Answers = { answers } }).ResponseAsync,
            r => r.Question, r => r.Cart, r => r.Notices);
        return created?.Cart?.CartId is { Length: > 0 } id ? id : null;
    }

    /// <summary>
    /// Calls the register, shows the cart and the notices it returns, and while it asks a question, asks the employee
    /// and calls again with the answer added to <paramref name="answers"/> (the request reads that map).
    /// </summary>
    private async Task<T?> AnsweredAsync<T>(MapField<string, string> answers, Func<Task<T>> call,
        Func<T, Interaction?> question, Func<T, Cart?> cart, Func<T, RepeatedField<Notice>> notices) where T : class
    {
        while (true)
        {
            T response = await call();
            foreach (Notice notice in notices(response)) Noticed?.Invoke(notice.Message);
            Show(cart(response));
            if (question(response) is not { } asked) return response;
            string? value = await Ask(asked);
            if (value is null)
            {
                // Given up: the register stops waiting for that answer, the cart stays as it was.
                if (Current is { } current) Show((await post.Client.Sales.DropQuestionAsync(new GetCartRequest { CartId = current.CartId })).Cart);
                return null;
            }
            answers[asked.Code] = value;
        }
    }

    /// <summary>Keeps the cart returned by the register (a late, older state of the same cart is ignored).</summary>
    private void Show(Cart? cart)
    {
        if (cart is null || cart.CartId.Length == 0) return;
        if (_ended.Contains(cart.CartId)) return; // a late answer about a sale already cancelled or sold
        if (Current is { } known && known.CartId == cart.CartId && known.UpdatedAt is { } at && cart.UpdatedAt is { } given && given.CompareTo(at) < 0) return;
        if (Current?.CartId != cart.CartId) LastSale = null;
        Current = cart;
        Changed?.Invoke();
    }

    /// <summary>The cart is gone on the register: it leaves the screen, unless a newer sale is already shown.</summary>
    private void Forget(string cartId)
    {
        _ended.Add(cartId);
        if (Current?.CartId != cartId) return;
        Current = null;
        Changed?.Invoke();
    }

    private void Sold(Transaction sale)
    {
        _ended.Add(sale.CartId);
        // Already handled (the event came first) and a new sale was started since: that new cart stays on screen.
        if (Current is { } current && current.CartId != sale.CartId) return;
        Current = null;
        LastSale = sale;
        Changed?.Invoke();
    }

    /// <summary>The cart changed from elsewhere (another tab, a payment terminal, the register): the screen follows.</summary>
    private async Task OnEventAsync(Event received)
    {
        string mine = Current?.CartId ?? string.Empty;
        if (mine.Length == 0) return;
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
            case Event.PayloadOneofCase.PaymentCompleted when received.PaymentCompleted.CartId == mine:
                try
                {
                    Cart paid = (await post.Client.Sales.GetCartAsync(new GetCartRequest { CartId = mine })).Cart;
                    // The payment answer may have finished the sale meanwhile: a sold cart never comes back on screen.
                    if (Current?.CartId == mine) Show(paid);
                }
                catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
                {
                    Forget(mine);
                }
                break;
            case Event.PayloadOneofCase.TransactionFinalized when received.TransactionFinalized.Transaction is { } done && done.CartId == mine:
                Sold(done);
                break;
            case Event.PayloadOneofCase.SaleAbandoned when received.SaleAbandoned.CartId == mine:
                Forget(mine);
                break;
            case Event.PayloadOneofCase.Notice when received.Notice is { Code: "sale_recorded" or "sale_not_recorded" } fate && fate.CartId == mine:
                await SettleAsync(mine);
                break;
        }
    }

    /// <summary>
    /// The server's answer to the closing was lost (refusal <c>sale_unconfirmed</c>): the register froze the cart, followed the
    /// sale by itself and now knows its fate (<c>HistoryRecoveryService.GetDocumentOutcome</c>). Recorded: it is the last sale.
    /// Not recorded: the cart is open again, with its payments.
    /// </summary>
    private async Task SettleAsync(string cartId)
    {
        HistoryDocumentOutcome outcome = await post.Client.HistoryRecovery.GetDocumentOutcomeAsync(new HistoryDocumentOutcomeRequest { DocumentId = cartId });
        if (outcome is { State: HistoryDocumentState.Recorded, Transaction: { } sold }) Sold(sold);
        else if (outcome.State == HistoryDocumentState.NotRecorded)
        {
            Cart open = (await post.Client.Sales.GetCartAsync(new GetCartRequest { CartId = cartId })).Cart;
            if (Current?.CartId == cartId) Show(open);
        }
    }

    /// <summary>Quantities travel in thousandths of a unit (3 units = 3000, 0.482 kg = 482).</summary>
    private static Quantity Units(decimal units) => new() { MilliUnits = (long)Math.Round(units * 1000m, MidpointRounding.AwayFromZero) };

    public void Dispose() => _events?.Dispose();
}
