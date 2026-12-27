using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// The host's sale on the contract (<see cref="SaleCart"/>), over a simulated link like <see cref="PostScreenTests"/>: the
/// cart is created on the first gesture, an extension question is asked and the gesture is replayed with its answer, the state
/// returned by the post wins (an older state does not replace it), the paid sale is finalised, a lost reply is settled
/// at the post, a cart gone makes room for a new one and another cart's events do not touch this one. No
/// engine runs: the link returns what the contract promises.
/// </summary>
public sealed class SaleCartTests
{
    private const string First = "019a0000-0000-7000-8000-0000000c0001";
    private const string Second = "019a0000-0000-7000-8000-0000000c0002";

    private static readonly Timestamp Earlier = Timestamp.FromDateTime(new DateTime(2026, 11, 13, 23, 0, 0, DateTimeKind.Utc));
    private static readonly Timestamp Later = Timestamp.FromDateTime(new DateTime(2026, 11, 13, 23, 1, 0, DateTimeKind.Utc));

    private static Cart Cart(string id, Timestamp at, params long[] lines)
    {
        Cart cart = new() { CartId = id, UpdatedAt = at, Status = CartStatus.Open };
        foreach (long cents in lines)
        {
            cart.Lines.Add(new CartLine { LineId = Guid.NewGuid().ToString("D"), ShownSubtotal = new Money { Cents = cents }, ItemKind = "product" });
        }
        return cart;
    }

    private static async Task<(PostScreen Screen, SaleCart Sale)> OpenAsync(PostScreenTests.FakeLink link, bool autoFinalize = true)
    {
        PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });
        return (screen, SaleCart.Open(screen, autoFinalize));
    }

    /// <summary>The first add opens the sale; the extension asks for the animal, the same add goes again with the answer.</summary>
    [Fact]
    public async Task The_first_gesture_opens_the_cart_and_an_extension_question_is_replayedAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<CreateCartRequest, CartResponse>(_ => new CartResponse { Cart = Cart(First, Earlier) })
            .Reply<AddItemRequest, CartResponse>(request => request.Answers.Count == 0
                ? new CartResponse { Question = new Interaction { Code = "pets.pet", Title = "Pour quel animal ?" } }
                : new CartResponse { Cart = Cart(First, Later, 4500) });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        List<string> asked = [];
        sale.Ask = question =>
        {
            asked.Add(question.Code);
            return Task.FromResult<string?>("019a0000-0000-7000-8000-0000000d0001");
        };

        CartResponse? added = await sale.ChangeAsync((cartId, answers) => screen.Client.Sales.AddItemAsync(
            new AddItemRequest { CartId = cartId, ProductId = "42", Answers = { answers } }).ResponseAsync, create: true);

        Assert.NotNull(added);
        Assert.Equal("pets.pet", Assert.Single(asked));
        Assert.Equal(1, link.Calls<CreateCartRequest>());
        List<AddItemRequest> adds = [.. link.Requests.OfType<AddItemRequest>()];
        Assert.Equal(2, adds.Count);
        Assert.All(adds, a => Assert.Equal(First, a.CartId));
        Assert.Equal("019a0000-0000-7000-8000-0000000d0001", adds[1].Answers["pets.pet"]);
        Assert.Equal(First, sale.CartId);
        Assert.True(sale.HasLines);
        Assert.Equal(4500, sale.Current!.Lines[0].ShownSubtotal.Cents);
    }

    /// <summary>
    /// A price changed in the catalogue: the post compares the cart (<c>GetCart</c> with <c>compare_catalog</c>) and names the
    /// line behind; with no item in the cart, nothing is asked.
    /// </summary>
    [Fact]
    public async Task The_post_compares_the_cart_with_the_catalog_after_a_price_changeAsync()
    {
        Cart behind = Cart(First, Later, 1150);
        behind.Lines[0].CatalogPriceChanged = true;
        behind.LinesBehindCatalog = 1;
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<GetCartRequest, CartResponse>(request => new CartResponse { Cart = request.CompareCatalog ? behind : Cart(First, Earlier, 1150) });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;

        Assert.Null(await sale.CompareCatalogAsync());
        Assert.DoesNotContain(link.Requests.OfType<GetCartRequest>(), r => r.CompareCatalog);

        sale.Show(Cart(First, Earlier, 1150));
        Cart? compared = await sale.CompareCatalogAsync();

        Assert.Equal(First, Assert.Single(link.Requests.OfType<GetCartRequest>(), r => r.CompareCatalog).CartId);
        Assert.Equal(1, compared?.LinesBehindCatalog);
        Assert.True(sale.Current!.Lines[0].CatalogPriceChanged);
    }

    /// <summary>
    /// Back to catalogue price: the cart is compared, then each line behind goes through <c>RepriceLine</c>; a line
    /// refused on its own (inactive item) is left and told, the others are repriced, a line up to date is not touched.
    /// </summary>
    [Fact]
    public async Task The_lines_behind_the_catalog_are_repriced_one_by_oneAsync()
    {
        Cart behind = Cart(First, Later, 1150, 2400, 999);
        behind.Lines[0].CatalogPriceChanged = true;
        behind.Lines[1].CatalogPriceChanged = true;
        behind.LinesBehindCatalog = 2;
        string inactive = behind.Lines[0].LineId;
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<GetCartRequest, CartResponse>(_ => new CartResponse { Cart = behind })
            .Reply<SaleRepriceLineRequest, CartResponse>(request => request.LineId == inactive
                ? throw PostScreenTests.Refused("product_inactive")
                : new CartResponse { Cart = Cart(First, Later, 1150, 2600, 999) });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier, 1150, 2400, 999));

        SaleRepriced done = await sale.RepriceBehindAsync();

        Assert.Equal(1, done.Repriced);
        Assert.NotNull(done.Refused);
        List<SaleRepriceLineRequest> sent = [.. link.Requests.OfType<SaleRepriceLineRequest>()];
        Assert.Equal([behind.Lines[0].LineId, behind.Lines[1].LineId], sent.Select(r => r.LineId));
        Assert.All(sent, r => Assert.Equal(First, r.CartId));
        Assert.Equal(2600, sale.Current!.Lines[1].ShownSubtotal.Cents);
    }

    /// <summary>A refusal of the whole sale (payment in progress) stops the repricing and comes back: the screen says so.</summary>
    [Fact]
    public async Task A_sale_wide_refusal_stops_the_repricingAsync()
    {
        Cart behind = Cart(First, Later, 1150, 2400);
        behind.Lines[0].CatalogPriceChanged = true;
        behind.Lines[1].CatalogPriceChanged = true;
        behind.LinesBehindCatalog = 2;
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<GetCartRequest, CartResponse>(_ => new CartResponse { Cart = behind })
            .Reply<SaleRepriceLineRequest, CartResponse>(_ => throw PostScreenTests.Refused("payment_in_progress"));
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier, 1150, 2400));

        RpcException refused = await Assert.ThrowsAsync<RpcException>(sale.RepriceBehindAsync);

        Assert.Equal("payment_in_progress", Refusal.Of(refused).Code);
        Assert.Equal(1, link.Calls<SaleRepriceLineRequest>());
    }

    /// <summary>The employee closes the question: the sale no longer waits for it (DropQuestion), nothing changes.</summary>
    [Fact]
    public async Task A_question_given_up_is_dropped_and_nothing_changesAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<CreateCartRequest, CartResponse>(_ => new CartResponse { Cart = Cart(First, Earlier) })
            .Reply<AddItemRequest, CartResponse>(_ => new CartResponse { Question = new Interaction { Code = "age.check" } })
            .Reply<GetCartRequest, CartResponse>(_ => new CartResponse { Cart = Cart(First, Later) });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;

        CartResponse? added = await sale.ChangeAsync((cartId, answers) => screen.Client.Sales.AddItemAsync(
            new AddItemRequest { CartId = cartId, ProductId = "7", Answers = { answers } }).ResponseAsync, create: true);

        Assert.Null(added);
        Assert.Equal(1, link.Calls<AddItemRequest>());
        Assert.Single(link.Requests.OfType<GetCartRequest>(), r => r.CartId == First);
        Assert.False(sale.HasLines);
    }

    /// <summary>The post wins: an older state of the same cart (late event) does not replace the most recent.</summary>
    [Fact]
    public async Task An_older_state_of_the_same_cart_never_replaces_a_newer_oneAsync()
    {
        (PostScreen screen, SaleCart sale) = await OpenAsync(PostScreenTests.Post());
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        int changes = 0;
        sale.Changed += () => changes++;

        sale.Show(Cart(First, Later, 1999, 500));
        sale.Show(Cart(First, Earlier, 1999));
        Assert.Equal(2, sale.Current!.Lines.Count);

        sale.Show(Cart(Second, Earlier));
        Assert.Equal(Second, sale.CartId);
        Assert.False(sale.HasLines);
        Assert.Equal(2, changes);
    }

    /// <summary>The payment that settles the sale closes it in the same call: the invoice shows until the next sale.</summary>
    [Fact]
    public async Task A_payment_that_settles_the_sale_closes_it_in_the_same_callAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse
            {
                Payment = new Payment { MethodCode = "cash", Amount = new Money { Cents = 2000 }, Status = PaymentStatus.Captured },
                ChangeDue = new Money { Cents = 241 },
                Transaction = new Transaction { TransactionId = First, CartId = First, ReceiptNumber = "RE5001234", ChangeDue = new Money { Cents = 241 } },
                Cart = Cart(First, Later, 1759),
            });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier, 1759));

        PaymentResponse? paid = await sale.PayAsync(new ProcessPaymentRequest { MethodCode = "cash", Amount = new Money { Cents = 2000 } });

        ProcessPaymentRequest sent = Assert.Single(link.Requests.OfType<ProcessPaymentRequest>());
        Assert.Equal(First, sent.CartId);
        Assert.True(sent.FinalizeWhenPaid);
        Assert.NotEmpty(sent.IdempotencyKey);
        Assert.NotNull(paid);
        Assert.Null(sale.Current);
        Assert.Equal("RE5001234", sale.LastSale!.ReceiptNumber);
        Assert.True(sale.Paying);
        Assert.Equal(0, link.Calls<FinalizeRequest>());

        sale.StartNew();
        Assert.Null(sale.LastSale);
        Assert.False(sale.Paying);
    }

    /// <summary>Paid without being closed (end refused or a question at the end): a host that finalises by itself resumes the end.</summary>
    [Fact]
    public async Task A_paid_cart_left_open_is_finalized_when_the_host_wants_itAsync()
    {
        Cart ready = Cart(First, Later, 1759);
        ready.ReadyToFinalize = true;
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<ProcessPaymentRequest, PaymentResponse>(_ => new PaymentResponse { Payment = new Payment { MethodCode = "interac" }, Cart = ready })
            .Reply<FinalizeRequest, TransactionResponse>(_ => new TransactionResponse { Transaction = new Transaction { TransactionId = First, ReceiptNumber = "RE5001235" } });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier, 1759));

        await sale.PayAsync(new ProcessPaymentRequest { MethodCode = "interac" });

        FinalizeRequest closing = Assert.Single(link.Requests.OfType<FinalizeRequest>());
        Assert.Equal(First, closing.CartId);
        Assert.Equal("RE5001235", sale.LastSale!.ReceiptNumber);
    }

    /// <summary>
    /// Answer of a payment lost (link down): the same payment tried again goes under the same key, the post takes it once. Another
    /// amount, or the next payment once answered or refused, has its own key.
    /// </summary>
    [Fact]
    public async Task A_payment_tried_again_after_a_lost_answer_keeps_its_keyAsync()
    {
        Queue<Func<PaymentResponse>> answers = new(
        [
            () => throw new RpcException(new Status(StatusCode.Unavailable, "Link down.")),
            () => new PaymentResponse { Payment = new Payment { MethodCode = "cash" }, Cart = Cart(First, Later, 1759) },
            () => throw PostScreenTests.Refused("overpayment"),
            () => throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Too late.")),
            () => new PaymentResponse { Payment = new Payment { MethodCode = "cash" }, Cart = Cart(First, Later, 1759) },
        ]);
        PostScreenTests.FakeLink link = PostScreenTests.Post().Reply<ProcessPaymentRequest, PaymentResponse>(_ => answers.Dequeue()());
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier, 1759));
        Task<PaymentResponse?> PayAsync(long cents) => sale.PayAsync(new ProcessPaymentRequest { MethodCode = "cash", Amount = new Money { Cents = cents } });

        await Assert.ThrowsAsync<RpcException>(() => PayAsync(1000));
        await PayAsync(1000);
        await Assert.ThrowsAsync<RpcException>(() => PayAsync(1000));
        await Assert.ThrowsAsync<RpcException>(() => PayAsync(1000));
        await PayAsync(500);

        string[] keys = [.. link.Requests.OfType<ProcessPaymentRequest>().Select(r => r.IdempotencyKey)];
        Assert.Equal(5, keys.Length);
        Assert.Equal(keys[0], keys[1]);
        Assert.Equal(4, keys.Distinct().Count());
    }

    /// <summary>Answer of the closing lost (link down): it goes again as it was, the answers to its questions included.</summary>
    [Fact]
    public async Task A_closing_tried_again_after_a_lost_answer_is_the_same_requestAsync()
    {
        int calls = 0;
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<FinalizeRequest, TransactionResponse>(_ => ++calls switch
            {
                1 => new TransactionResponse { Question = new Interaction { Code = "loyalty.card", Title = "Carte ?" } },
                2 => throw new RpcException(new Status(StatusCode.Unavailable, "Link down.")),
                _ => new TransactionResponse { Transaction = new Transaction { TransactionId = First, ReceiptNumber = "RE5001237" } },
            });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Ask = _ => Task.FromResult<string?>("yes");
        sale.Show(Cart(First, Earlier, 1759));

        await Assert.ThrowsAsync<RpcException>(sale.FinalizeAsync);
        Transaction? recorded = await sale.FinalizeAsync();

        Assert.Equal("RE5001237", recorded?.ReceiptNumber);
        FinalizeRequest last = link.Requests.OfType<FinalizeRequest>().Last();
        Assert.Equal("yes", last.Answers["loyalty.card"]);
        Assert.Single(link.Requests.OfType<FinalizeRequest>().Select(r => r.IdempotencyKey).Distinct());
    }

    /// <summary>The sale changes while its cart is read again: the late answer, or the cart no longer found, leaves the new sale alone.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_read_that_comes_back_late_never_replaces_the_next_saleAsync(bool found)
    {
        SaleCart? sale = null;
        PostScreenTests.FakeLink link = PostScreenTests.Post().Reply<GetCartRequest, CartResponse>(_ =>
        {
            sale!.Show(Cart(Second, Earlier, 500));
            return found ? new CartResponse { Cart = Cart(First, Later, 1759) } : throw new RpcException(new Status(StatusCode.NotFound, "Gone."));
        });
        (PostScreen screen, sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;

        sale.Show(Cart(First, Earlier, 1759));
        await sale.RefreshAsync();
        Assert.Equal(Second, sale.CartId);

        sale.Show(Cart(First, Earlier, 1759));
        Assert.Null(await sale.CompareCatalogAsync());
        Assert.Equal(Second, sale.CartId);
    }

    /// <summary>Reply lost at the end (<c>sale_unconfirmed</c>): the post says the sale is recorded, it shows as sold.</summary>
    [Fact]
    public async Task A_lost_closing_answer_is_settled_by_the_postAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<FinalizeRequest, TransactionResponse>(_ => throw PostScreenTests.Refused("sale_unconfirmed"))
            .Reply<HistoryDocumentOutcomeRequest, HistoryDocumentOutcome>(request => new HistoryDocumentOutcome
            {
                State = HistoryDocumentState.Recorded,
                Number = "RE5001236",
                Transaction = new Transaction { TransactionId = request.DocumentId, ReceiptNumber = "RE5001236" },
            });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier, 1759));

        Transaction? recorded = await sale.FinalizeAsync();

        Assert.Equal("RE5001236", recorded?.ReceiptNumber);
        Assert.Equal(First, Assert.Single(link.Requests.OfType<HistoryDocumentOutcomeRequest>()).DocumentId);
        Assert.Null(sale.Current);
        Assert.Equal("RE5001236", sale.LastSale?.ReceiptNumber);
    }

    /// <summary>A cart gone meanwhile (not found at the post) makes room for a new one, and the same add goes there.</summary>
    [Fact]
    public async Task A_cart_gone_meanwhile_gives_way_to_a_new_one_for_the_same_gestureAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<CreateCartRequest, CartResponse>(_ => new CartResponse { Cart = Cart(Second, Earlier) })
            .Reply<GetCartRequest, CartResponse>(_ => throw new RpcException(new Status(StatusCode.NotFound, "Panier introuvable.")))
            .Reply<AddItemRequest, CartResponse>(request => request.CartId == First
                ? throw new RpcException(new Status(StatusCode.NotFound, "Panier introuvable."))
                : new CartResponse { Cart = Cart(Second, Later, 1999) });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier));

        await sale.ChangeAsync((cartId, answers) => screen.Client.Sales.AddItemAsync(
            new AddItemRequest { CartId = cartId, ProductId = "42", Answers = { answers } }).ResponseAsync, create: true);

        Assert.Equal(Second, sale.CartId);
        Assert.True(sale.HasLines);
        Assert.Collection(link.Requests.OfType<AddItemRequest>(), a => Assert.Equal(First, a.CartId), a => Assert.Equal(Second, a.CartId));
    }

    /// <summary>An add refused for another reason (item not found, cart still there) comes back as is.</summary>
    [Fact]
    public async Task A_refusal_on_a_cart_still_there_is_not_retriedAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<GetCartRequest, CartResponse>(_ => new CartResponse { Cart = Cart(First, Earlier) })
            .Reply<AddItemRequest, CartResponse>(_ => throw new RpcException(new Status(StatusCode.NotFound, "Article introuvable.")));
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier));

        await Assert.ThrowsAsync<RpcException>(() => sale.ChangeAsync((cartId, answers) => screen.Client.Sales.AddItemAsync(
            new AddItemRequest { CartId = cartId, ProductId = "999", Answers = { answers } }).ResponseAsync, create: true));

        Assert.Equal(First, sale.CartId);
        Assert.Equal(0, link.Calls<CreateCartRequest>());
    }

    /// <summary>
    /// The cart's events keep it up to date; another cart's (add, abandon) do not touch it. The last
    /// event, of the screen's cart, is seen only once the other's abandon is delivered: the abandon was read, and ignored.
    /// </summary>
    [Fact]
    public async Task The_cart_follows_its_own_events_onlyAsync()
    {
        Timestamp latest = Timestamp.FromDateTime(new DateTime(2026, 11, 13, 23, 2, 0, DateTimeKind.Utc));
        PostScreenTests.FakeLink link = PostScreenTests.Post();
        link.Events.Add([
            new Event { EventId = "a1", CartItemAdded = new CartItemAddedEvent { CartId = Second, Cart = Cart(Second, Later, 100, 200, 300) } },
            new Event { EventId = "a2", CartItemAdded = new CartItemAddedEvent { CartId = First, Cart = Cart(First, Later, 1999, 500) } },
            new Event { EventId = "a3", SaleAbandoned = new SaleAbandonedEvent { CartId = Second } },
            new Event { EventId = "a4", CartUpdated = new CartUpdatedEvent { CartId = First, Cart = Cart(First, latest, 1999, 500, 250) } },
        ]);
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier, 1999));

        link.Open.TrySetResult();

        await PostScreenTests.Eventually(() => sale.Current?.Lines.Count == 3);
        Assert.Equal(First, sale.CartId);
        Assert.True(sale.HasCart);
    }

    /// <summary>
    /// The sale screen waits for its reads (SALE profile) on its cart: the input state (announced quantity) then each
    /// read reach it, in order.
    /// </summary>
    [Fact]
    public async Task The_sale_screen_receives_the_reads_of_its_cartAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post();
        link.Live<ScanFeed>(Task.CompletedTask,
            new ScanFeed { State = new ScanInputState { Current = true, NextQuantity = new Quantity { MilliUnits = 3000 } } },
            new ScanFeed { Read = new ScanResult { ScanId = "s1", Found = true, Type = ScanType.Product, Cart = Cart(First, Later, 5997) } });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });
        List<ScanFeed> received = [];

        using (screen.ExpectSale(First, item =>
        {
            lock (received) received.Add(item);
            return Task.CompletedTask;
        }))
        {
            await PostScreenTests.Eventually(() =>
            {
                lock (received) return received.Count == 2;
            });
        }

        Assert.Equal(3000, received[0].State.NextQuantity.MilliUnits);
        Assert.Equal("s1", received[1].Read.ScanId);
        ScanExpectRequest expected = Assert.IsType<ScanExpectRequest>(Assert.Single(link.Requests, r => r is ScanExpectRequest));
        Assert.Equal(ScanProfilePreset.Sale, expected.Preset);
        Assert.Equal(ScanExpectMode.Resolve, expected.Mode);
        Assert.Equal(First, expected.CartId);
    }

    /// <summary>The post abandons the sale (timeout): it leaves the screen.</summary>
    [Fact]
    public async Task The_abandoned_cart_leaves_the_screenAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post();
        link.Events.Add([new Event { EventId = "s1", SaleAbandoned = new SaleAbandonedEvent { CartId = First } }]);
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;
        sale.Show(Cart(First, Earlier, 1999));

        link.Open.TrySetResult();

        await PostScreenTests.Eventually(() => sale.Current is null);
        Assert.False(sale.HasCart);
    }

    /// <summary>
    /// Sale screen reopened after a restart: the paid sale the post kept, reopened through the contract
    /// (<c>ListKeptPaidSales</c>), becomes the current sale again before any other open sale of the shift.
    /// </summary>
    [Fact]
    public async Task A_kept_paid_sale_comes_back_when_the_sale_screen_opensAsync()
    {
        Cart paid = Cart(Second, Earlier, 2299);
        paid.Status = CartStatus.PaymentPending;
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<SessionGetRequest, SessionState>(_ => OpenShift())
            .Reply<HistoryKeptSalesRequest, HistoryKeptSalesResponse>(_ => new HistoryKeptSalesResponse
            {
                Sales = { new HistoryKeptSale { CartId = Second, Paid = new Money { Cents = 2299 } } },
            })
            .Reply<GetCartRequest, CartResponse>(request => new CartResponse { Cart = request.CartId == Second ? paid : Cart(First, Later) })
            .Reply<SaleOpenCartsRequest, SaleOpenCartsResponse>(_ => new SaleOpenCartsResponse
            {
                Carts = { new SaleOpenCart { CartId = First, ShiftId = "019a0000-0000-7000-8000-0000000e0001" } },
            });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;

        await sale.RestoreAsync();

        Assert.Equal(Second, sale.CartId);
        Assert.True(sale.InPayment);
        Assert.Equal(0, link.Calls<SaleOpenCartsRequest>());
    }

    /// <summary>Without a kept sale, or when the read fails, the shift's open sale comes back as before.</summary>
    [Fact]
    public async Task Without_a_kept_sale_the_open_cart_of_the_shift_comes_backAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<SessionGetRequest, SessionState>(_ => OpenShift())
            .Reply<GetCartRequest, CartResponse>(_ => new CartResponse { Cart = Cart(First, Later, 1999) })
            .Reply<SaleOpenCartsRequest, SaleOpenCartsResponse>(_ => new SaleOpenCartsResponse
            {
                Carts = { new SaleOpenCart { CartId = First, ShiftId = "019a0000-0000-7000-8000-0000000e0001" } },
            });
        (PostScreen screen, SaleCart sale) = await OpenAsync(link);
        await using PostScreen opened = screen;
        await using SaleCart cart = sale;

        await sale.RestoreAsync();

        Assert.Equal(First, sale.CartId);
        Assert.Equal(1, link.Calls<HistoryKeptSalesRequest>());
    }

    private static SessionState OpenShift()
        => new()
        {
            Revision = 1,
            User = new UserSummary { UserId = "12", Login = "marie", DisplayName = "Marie" },
            Shift = new Shift { ShiftId = "019a0000-0000-7000-8000-0000000e0001", Status = ShiftStatus.Open },
        };
}
