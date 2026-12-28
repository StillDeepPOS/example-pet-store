using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// History and refunds on the contract, over a simulated link like <see cref="PostScreenTests"/>: invoice search
/// (full number without dates, words over the period at the post's midnights), refund (lines that can still be returned,
/// exact remainder, shown total sent under the gesture's key, extension question replayed), notice of the money to give back,
/// receipt read. No engine runs; the screens themselves are checked by running the posts.
/// </summary>
public sealed class HistoryTests
{
    private const string Sale = "019a0000-0000-7000-8000-0000000a0001";
    private const string Kibble = "019a0000-0000-7000-8000-0000000b0001";
    private const string Rounding = "019a0000-0000-7000-8000-0000000b0002";
    private const string Seeds = "019a0000-0000-7000-8000-0000000b0003";
    private const string Toy = "019a0000-0000-7000-8000-0000000b0004";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-CA");

    private static Task<PostScreen> OpenAsync(PostScreenTests.FakeLink link, CultureInfo? culture = null)
        => PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique", Culture = culture ?? CultureInfo.GetCultureInfo("fr-CA") });

    private static Timestamp Utc(int year, int month, int day, int hour)
        => Timestamp.FromDateTime(new DateTime(year, month, day, hour, 0, 0, DateTimeKind.Utc));

    private static Money Cents(long cents) => new() { Cents = cents };

    private static Quantity Milli(long milliUnits) => new() { MilliUnits = milliUnits };

    /// <summary>Kibble (3 sold, 1 returned), cash rounding, bulk seeds and a toy sold as non-refundable.</summary>
    private static Transaction Sold() => new()
    {
        TransactionId = Sale,
        ReceiptNumber = "RE5000100",
        Lines =
        {
            new TransactionLine { LineId = Kibble, DisplayName = "Croquettes", Quantity = Milli(3000), RefundedQuantity = Milli(1000), RefundableQuantity = Milli(2000) },
            new TransactionLine { LineId = Rounding, DisplayName = "Arrondi", ItemKind = "rounding", Quantity = Milli(1000), RefundableQuantity = Milli(0) },
            new TransactionLine { LineId = Seeds, DisplayName = "Graines", SaleUnit = "kg", Quantity = Milli(1235), RefundableQuantity = Milli(1235) },
            new TransactionLine { LineId = Toy, DisplayName = "Jouet", NotRefundable = true, Quantity = Milli(1000), RefundableQuantity = Milli(0) },
        },
    };

    private static HistoryRefundBreakdown InCash(long cents) => new()
    {
        Total = Cents(cents),
        Rounding = Cents(2),
        Tenders = { new HistoryRefundTender { MethodCode = "cash", DisplayName = "Comptant", IsCash = true, Amount = Cents(cents) } },
    };

    /// <summary>A full document number (a ticket gives its sale's invoice) is searched over all dates, without converting the period.</summary>
    [Fact]
    public async Task A_full_document_number_is_searched_on_every_dateAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<ScanParseCodeRequest, ScanParsedCode>(request => new ScanParsedCode
            {
                Code = request.Text,
                DetectedType = ScanType.Receipt,
                Document = new ScanDocument { Kind = "BI", InvoiceNumber = "RE5000100", Line = 2, Entry = 1 },
            })
            .Reply<SearchTransactionsRequest, SearchTransactionsResponse>(_ => new SearchTransactionsResponse
            {
                Items = { new TransactionSummary { TransactionId = Sale, InvoiceNumber = "RE5000100" } },
            });
        await using PostScreen screen = await OpenAsync(link);

        InvoiceSearchResult found = await InvoiceSearch.SearchAsync(screen, " BI5000100-2-1 ", new DateTime(2026, 10, 14), new DateTime(2026, 11, 13));

        Assert.True(found.Invoice);
        Assert.Equal(Sale, Assert.Single(found.Items).TransactionId);
        Assert.Equal("BI5000100-2-1", Assert.Single(link.Requests.OfType<ScanParseCodeRequest>()).Text);
        SearchTransactionsRequest asked = Assert.Single(link.Requests.OfType<SearchTransactionsRequest>());
        Assert.Equal("RE5000100", asked.InvoiceNumber);
        Assert.Empty(asked.Query);
        Assert.Null(asked.DateFrom);
        Assert.Null(asked.DateTo);
        Assert.Equal(InvoiceSearch.PageSize, asked.Pagination.PageSize);
        Assert.Equal(0, link.Calls<SessionToUtcRequest>());
    }

    /// <summary>Words are searched over the period: from the first day's midnight to the midnight after the last, given by the post.</summary>
    [Fact]
    public async Task Words_are_searched_on_the_days_of_the_postAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<ScanParseCodeRequest, ScanParsedCode>(request => new ScanParsedCode { Code = request.Text })
            .Reply<SessionToUtcRequest, SessionToUtcResponse>(_ => new SessionToUtcResponse
            {
                Zone = "America/Toronto",
                Instants = { Utc(2026, 10, 14, 4), Utc(2026, 11, 14, 5) },
            })
            .Reply<SearchTransactionsRequest, SearchTransactionsResponse>(_ => new SearchTransactionsResponse());
        await using PostScreen screen = await OpenAsync(link);

        InvoiceSearchResult found = await InvoiceSearch.SearchAsync(screen, "tremblay", new DateTime(2026, 10, 14), new DateTime(2026, 11, 13, 16, 30, 0));

        Assert.False(found.Invoice);
        Assert.Empty(found.Items);
        SessionToUtcRequest walls = Assert.Single(link.Requests.OfType<SessionToUtcRequest>());
        Assert.Equal(["2026-10-14T00:00:00", "2026-11-14T00:00:00"], walls.Walls);
        Assert.Equal(SessionTimeSource.Post, walls.Source);
        SearchTransactionsRequest asked = Assert.Single(link.Requests.OfType<SearchTransactionsRequest>());
        Assert.Equal("tremblay", asked.Query);
        Assert.Empty(asked.InvoiceNumber);
        Assert.Equal(Utc(2026, 10, 14, 4), asked.DateFrom);
        Assert.Equal(Utc(2026, 11, 14, 5), asked.DateTo);
    }

    /// <summary>Text the post does not read as a code stays a search; an open-ended period has a single bound.</summary>
    [Fact]
    public async Task A_text_that_is_no_code_is_still_searchedAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<ScanParseCodeRequest, ScanParsedCode>(_ => throw new RpcException(new Status(StatusCode.InvalidArgument, "Code illisible."),
                new Metadata { { Refusal.FailureCodeTrailer, "scan_invalid" } }))
            .Reply<SessionToUtcRequest, SessionToUtcResponse>(_ => new SessionToUtcResponse { Instants = { Utc(2026, 10, 14, 4) } })
            .Reply<SearchTransactionsRequest, SearchTransactionsResponse>(_ => new SearchTransactionsResponse());
        await using PostScreen screen = await OpenAsync(link);

        InvoiceSearchResult found = await InvoiceSearch.SearchAsync(screen, "Marie\tTremblay", new DateTime(2026, 10, 14), null);

        Assert.False(found.Invoice);
        Assert.Equal(["2026-10-14T00:00:00"], Assert.Single(link.Requests.OfType<SessionToUtcRequest>()).Walls);
        SearchTransactionsRequest asked = Assert.Single(link.Requests.OfType<SearchTransactionsRequest>());
        Assert.Equal("Marie\tTremblay", asked.Query);
        Assert.Equal(Utc(2026, 10, 14, 4), asked.DateFrom);
        Assert.Null(asked.DateTo);
    }

    /// <summary>Only the post says what can still be returned: neither the cash rounding nor an item sold as non-refundable.</summary>
    [Fact]
    public async Task Only_the_lines_the_post_still_refunds_are_offeredAsync()
    {
        await using PostScreen screen = await OpenAsync(PostScreenTests.Post());

        RefundDraft draft = new(screen, Sold(), new HistoryRefundOptions { CanRefund = true });

        Assert.Equal([Kibble, Seeds], draft.Lines.Select(line => line.LineId));
        Assert.True(ContractIds.TryGuid(draft.IdempotencyKey, out _));
    }

    /// <summary>
    /// The preview carries the chosen lines (the remainder left as is goes exact, <c>rest</c>); the refund goes with the
    /// shown total, under the gesture's key, with the reason.
    /// </summary>
    [Fact]
    public async Task The_refund_goes_at_the_total_shown_under_its_keyAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<RefundTransactionRequest, HistoryRefundPreview>(_ => new HistoryRefundPreview { Refund = InCash(1235) })
            .Reply<RefundTransactionRequest, TransactionResponse>(_ => new TransactionResponse
            {
                Transaction = new Transaction { ReceiptNumber = "RF5000012" },
                Refund = InCash(1235),
            });
        await using PostScreen screen = await OpenAsync(link);
        RefundDraft draft = new(screen, Sold(), new HistoryRefundOptions { CanRefund = true });
        RefundPick[] picks = [new(Kibble, 1m), new(Seeds, null)];

        HistoryRefundBreakdown? shown = await draft.PreviewAsync(picks, string.Empty, returnToInventory: true);
        TransactionResponse? done = await draft.RefundAsync(picks, string.Empty, "Défectueux", returnToInventory: true);

        Assert.Equal(1235, shown!.Total.Cents);
        Assert.Equal("RF5000012", done!.Transaction.ReceiptNumber);
        RefundTransactionRequest[] sent = [.. link.Requests.OfType<RefundTransactionRequest>()];
        Assert.Equal(2, sent.Length);
        RefundTransactionRequest preview = sent[0];
        Assert.Equal(Sale, preview.OriginalTransactionId);
        Assert.Empty(preview.Reason);
        Assert.Empty(preview.IdempotencyKey);
        Assert.Equal(Kibble, preview.Lines[0].LineId);
        Assert.Equal(1000, preview.Lines[0].Quantity.MilliUnits);
        Assert.False(preview.Lines[0].Rest);
        Assert.Equal(Seeds, preview.Lines[1].LineId);
        Assert.True(preview.Lines[1].Rest);
        RefundTransactionRequest refund = sent[1];
        Assert.Equal(1235, refund.ExpectedRefund.Cents);
        Assert.Equal(draft.IdempotencyKey, refund.IdempotencyKey);
        Assert.Equal("Défectueux", refund.Reason);
        Assert.True(refund.ReturnToInventory);
        Assert.Empty(refund.MethodCode);
    }

    /// <summary>
    /// Giving the money back although the company credits a card: the preview and the refund go without a method, with
    /// <c>money_back</c>; the engine splits by the sale's methods and the preview's total goes with the request.
    /// </summary>
    [Fact]
    public async Task Money_back_goes_by_the_methods_of_the_sale_at_the_total_shownAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<RefundTransactionRequest, HistoryRefundPreview>(_ => new HistoryRefundPreview { Refund = InCash(1235) })
            .Reply<RefundTransactionRequest, TransactionResponse>(_ => new TransactionResponse { Transaction = new Transaction(), Refund = InCash(1235) });
        await using PostScreen screen = await OpenAsync(link);
        RefundDraft draft = new(screen, Sold(), new HistoryRefundOptions { CanRefund = true, OtherMethodAllowed = true });

        await draft.PreviewAsync([new(Kibble, 1m)], string.Empty, returnToInventory: true, moneyBack: true);
        await draft.RefundAsync([new(Kibble, 1m)], string.Empty, "Défectueux", returnToInventory: true, moneyBack: true);

        RefundTransactionRequest[] sent = [.. link.Requests.OfType<RefundTransactionRequest>()];
        Assert.All(sent, r => Assert.Equal((true, string.Empty), (r.MoneyBack, r.MethodCode)));
        Assert.Equal(1235, sent[1].ExpectedRefund.Cents);
    }

    /// <summary>A total shown for other lines is not sent: only the post judges the refund sent.</summary>
    [Fact]
    public async Task A_total_shown_for_other_lines_is_not_sentAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<RefundTransactionRequest, HistoryRefundPreview>(_ => new HistoryRefundPreview { Refund = InCash(1235) })
            .Reply<RefundTransactionRequest, TransactionResponse>(_ => new TransactionResponse { Transaction = new Transaction(), Refund = InCash(2470) });
        await using PostScreen screen = await OpenAsync(link);
        RefundDraft draft = new(screen, Sold(), new HistoryRefundOptions { CanRefund = true });

        await draft.PreviewAsync([new(Kibble, 1m)], string.Empty, returnToInventory: true);
        await draft.RefundAsync([new(Kibble, 2m)], string.Empty, "Change d'avis", returnToInventory: true);

        RefundTransactionRequest refund = link.Requests.OfType<RefundTransactionRequest>().Last();
        Assert.Null(refund.ExpectedRefund);
        Assert.Equal(2000, refund.Lines[0].Quantity.MilliUnits);
    }

    /// <summary>An extension asks first: nothing is recorded, the question is asked and the same request goes again, same key, with the answer.</summary>
    [Fact]
    public async Task An_extension_question_is_asked_then_the_refund_replayedAsync()
    {
        List<int> answersAtCall = [];
        List<string> keys = [];
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<RefundTransactionRequest, TransactionResponse>(request =>
            {
                answersAtCall.Add(request.Answers.Count);
                keys.Add(request.IdempotencyKey);
                return request.Answers.TryGetValue("returns.receipt", out string? answer) && answer == "yes"
                    ? new TransactionResponse { Transaction = new Transaction { ReceiptNumber = "RF5000013" }, Refund = InCash(500) }
                    : new TransactionResponse { Question = new Interaction { Code = "returns.receipt", Title = "Le client a-t-il le reçu ?" } };
            });
        await using PostScreen screen = await OpenAsync(link);
        List<string> asked = [];
        RefundDraft draft = new(screen, Sold(), new HistoryRefundOptions { CanRefund = true })
        {
            Ask = question =>
            {
                asked.Add(question.Code);
                return Task.FromResult<string?>("yes");
            },
        };

        TransactionResponse? done = await draft.RefundAsync([new(Kibble, null)], "cash", "Erreur de caisse", returnToInventory: false);

        Assert.Equal("RF5000013", done!.Transaction.ReceiptNumber);
        Assert.Equal(["returns.receipt"], asked);
        Assert.Equal([0, 1], answersAtCall);
        Assert.Equal([draft.IdempotencyKey, draft.IdempotencyKey], keys);
        Assert.Equal("cash", link.Requests.OfType<RefundTransactionRequest>().Last().MethodCode);
    }

    /// <summary>The employee gives up on the question: nothing is recorded and nothing is sent again.</summary>
    [Fact]
    public async Task A_question_left_unanswered_records_nothingAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<RefundTransactionRequest, TransactionResponse>(_ => new TransactionResponse { Question = new Interaction { Code = "returns.receipt" } });
        await using PostScreen screen = await OpenAsync(link);
        RefundDraft draft = new(screen, Sold(), new HistoryRefundOptions { CanRefund = true });

        TransactionResponse? done = await draft.RefundAsync([new(Kibble, null)], string.Empty, "Défectueux", returnToInventory: true);

        Assert.Null(done);
        Assert.Equal(1, link.Calls<RefundTransactionRequest>());
    }

    /// <summary>A preview the post refuses reaches the dialog, which leaves the amount unknown; an extension question computes nothing.</summary>
    [Fact]
    public async Task A_preview_refused_or_asked_shows_no_amountAsync()
    {
        PostScreenTests.FakeLink asking = PostScreenTests.Post()
            .Reply<RefundTransactionRequest, HistoryRefundPreview>(_ => new HistoryRefundPreview { Question = new Interaction { Code = "returns.receipt" } });
        await using PostScreen screen = await OpenAsync(asking);
        RefundDraft draft = new(screen, Sold(), new HistoryRefundOptions { CanRefund = true });

        Assert.Null(await draft.PreviewAsync([new(Kibble, null)], string.Empty, returnToInventory: true));

        PostScreenTests.FakeLink refusing = PostScreenTests.Post()
            .Reply<RefundTransactionRequest, HistoryRefundPreview>(_ => throw PostScreenTests.Refused("shift_closed"));
        await using PostScreen refused = await OpenAsync(refusing);
        RefundDraft other = new(refused, Sold(), new HistoryRefundOptions { CanRefund = true });

        RpcException failure = await Assert.ThrowsAsync<RpcException>(() => other.PreviewAsync([new(Kibble, null)], "interac", returnToInventory: true));
        Assert.Equal("Ce quart est fermé.", refused.Explain(failure));
    }

    [Fact]
    public async Task A_refund_of_nothing_names_no_methodAsync()
    {
        await using PostScreen french = await OpenAsync(PostScreenTests.Post());
        await using PostScreen english = await OpenAsync(PostScreenTests.Post(), English);
        TransactionResponse free = new() { Transaction = new Transaction { ReceiptNumber = "RF5000013" }, Refund = new HistoryRefundBreakdown() };

        Assert.Equal("RF5000013 : rien à rendre.", RefundDraft.DoneNotice(free, french.Format));
        Assert.Equal("RF5000013: nothing to give back.", RefundDraft.DoneNotice(free, english.Format));
    }

    /// <summary>The money to give back, as the register announced it: the total for a single method, method by method otherwise, in the screen's language.</summary>
    [Fact]
    public async Task The_money_to_give_back_is_told_like_the_registerAsync()
    {
        await using PostScreen french = await OpenAsync(PostScreenTests.Post());
        await using PostScreen english = await OpenAsync(PostScreenTests.Post(), English);
        TransactionResponse single = new() { Transaction = new Transaction { ReceiptNumber = "RF5000012" }, Refund = InCash(1235) };
        TransactionResponse split = new()
        {
            Transaction = new Transaction(),
            Refund = new HistoryRefundBreakdown
            {
                Total = Cents(1495),
                Tenders =
                {
                    new HistoryRefundTender { MethodCode = "cash", DisplayName = "Comptant", Amount = Cents(495) },
                    new HistoryRefundTender { MethodCode = "interac", DisplayName = "Interac", Amount = Cents(1000) },
                },
            },
        };

        Assert.Equal($"RF5000012 : rendre {french.Format.Cents(1235)} en Comptant.", RefundDraft.DoneNotice(single, french.Format));
        Assert.Equal($"Remboursement : rendre {french.Format.Cents(495)} en Comptant et {french.Format.Cents(1000)} en Interac.",
            RefundDraft.DoneNotice(split, french.Format));
        Assert.Equal("RF5000012 - refund due: $12.35 in Comptant.", RefundDraft.DoneNotice(single, english.Format));
        Assert.Equal("Refund due: $4.95 in Comptant and $10.00 in Interac.", RefundDraft.DoneNotice(split, english.Format));
    }

    /// <summary>A scanned receipt, refund or ticket names its sale; any other stream item names nothing.</summary>
    [Fact]
    public void A_receipt_read_names_its_sale()
    {
        Assert.Equal(Guid.Parse(Sale), PostScreen.SaleOf(new ScanFeed { Read = new ScanResult { Receipt = new ScanReceipt { TransactionId = Sale } } }));
        Assert.Null(PostScreen.SaleOf(new ScanFeed { Read = new ScanResult { Customer = new ScanCustomer() } }));
        Assert.Null(PostScreen.SaleOf(new ScanFeed { State = new ScanInputState { Current = true } }));
        Assert.Null(PostScreen.SaleOf(new ScanFeed { Read = new ScanResult { Receipt = new ScanReceipt() } }));
    }
}
