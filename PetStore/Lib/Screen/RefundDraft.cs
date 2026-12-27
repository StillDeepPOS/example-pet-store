using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Refund of a sale through the contract. The open shift's options (<c>HistoryRefundService.GetRefundOptions</c>: refundable
/// or not, methods offered, other method allowed) say what the dialog offers; the post's preview (<c>PreviewRefund</c>) tells
/// at every change the total, the cash rounding and each method's share; the refund (<c>SalesService.RefundTransaction</c>)
/// is sent at the total shown (<c>expected_refund</c>: a total that changed is refused, <c>refund_changed</c>), under a key
/// kept for its retries. An extension's question goes through <see cref="Ask"/> and the request is sent again, same key,
/// with the answer. No computation here: remaining quantities, amounts and methods come from the post.
/// </summary>
public sealed class RefundDraft
{
    /// <summary>What the dialog says when the clerk picks a method other than the sale's (the register's text).</summary>
    public const string OtherMethodNotice =
        "Tout par ce mode : au-delà de ce qu'il a reçu de la vente, exige la permission « Rembourser par un autre mode » (sales.refund_other_method).";

    private readonly PostScreen _screen;
    private RefundTransactionRequest? _previewed;
    private HistoryRefundBreakdown? _shown;

    public RefundDraft(PostScreen screen, Transaction sale, HistoryRefundOptions options)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(sale);
        ArgumentNullException.ThrowIfNull(options);
        _screen = screen;
        Sale = sale;
        Options = options;
        Lines = [.. sale.Lines.Where(line => line.RefundableQuantity is { MilliUnits: > 0 })];
    }

    /// <summary>The sale as the post read it again (<c>GetTransaction</c>).</summary>
    public Transaction Sale { get; }

    /// <summary>What the open shift may do with the sale: methods offered, other method allowed.</summary>
    public HistoryRefundOptions Options { get; }

    /// <summary>
    /// Lines that can still be refunded (the post's <c>refundable_quantity</c>), in invoice order: neither the cash rounding line
    /// (the refund carries its own), nor a non-refundable item sold, nor a line already fully refunded.
    /// </summary>
    public IReadOnlyList<TransactionLine> Lines { get; }

    /// <summary>The refund's key, the same for every retry of this gesture; it becomes the refund's id.</summary>
    public string IdempotencyKey { get; } = ContractIds.Text(Guid.CreateVersion7());

    /// <summary>Answers an extension's question; null = the screen gives up, nothing is recorded.</summary>
    public Func<Interaction, Task<string?>> Ask { get; set; } = static _ => Task.FromResult<string?>(null);

    /// <summary>What the open shift may do with this sale (<c>HistoryRefundService.GetRefundOptions</c>), with no right required.</summary>
    public static async Task<HistoryRefundOptions> OptionsAsync(PostScreen screen, string transactionId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(screen);
        return await screen.Client.HistoryRefund.GetRefundOptionsAsync(new HistoryRefundOptionsRequest { TransactionId = transactionId ?? string.Empty },
            cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
    }

    /// <summary>
    /// What this refund would give back, without recording anything: total, cash rounding and each method's share
    /// (<paramref name="methodCode"/> empty: the company's choice; <paramref name="moneyBack"/>: through the sale's methods
    /// even when it credits a card). Null when an extension asks first. Throws <see cref="Grpc.Core.RpcException"/> when the
    /// post would refuse it.
    /// </summary>
    public async Task<HistoryRefundBreakdown?> PreviewAsync(IReadOnlyList<RefundPick> picks, string? methodCode, bool returnToInventory, CancellationToken ct = default, bool moneyBack = false)
    {
        RefundTransactionRequest request = Request(picks, methodCode, returnToInventory, string.Empty, moneyBack);
        HistoryRefundPreview preview = await _screen.Client.HistoryRefund.PreviewRefundAsync(request, cancellationToken: ct).ResponseAsync.ConfigureAwait(true);
        if (preview.Refund is not { } refund)
        {
            return null;
        }
        _previewed = request;
        _shown = refund;
        return refund;
    }

    /// <summary>
    /// Refunds the chosen lines. The total of the last preview goes with the request when it covers these lines, this method and
    /// this return to stock. Null when the screen gives up on an extension's question: nothing is recorded.
    /// </summary>
    public async Task<TransactionResponse?> RefundAsync(IReadOnlyList<RefundPick> picks, string? methodCode, string reason, bool returnToInventory, bool moneyBack = false)
    {
        RefundTransactionRequest request = Request(picks, methodCode, returnToInventory, reason, moneyBack);
        if (_previewed is { } previewed && _shown is { } shown && previewed.Equals(Request(picks, methodCode, returnToInventory, string.Empty, moneyBack)))
        {
            request.ExpectedRefund = shown.Total;
        }
        request.IdempotencyKey = IdempotencyKey;
        while (true)
        {
            TransactionResponse response = await _screen.Client.Sales.RefundTransactionAsync(request).ResponseAsync.ConfigureAwait(true);
            if (response.Question is not { } asked)
            {
                return response;
            }
            string? value = await Ask(asked).ConfigureAwait(true);
            if (value is null)
            {
                return null;
            }
            request.Answers[asked.Code] = value;
        }
    }

    /// <summary>
    /// What the cashier gives back, as the register announced it: « RF5000012 : rendre 12,35 $ en Comptant. », method by method
    /// when it is split (« ... 4,95 $ en Comptant et 10,00 $ en Interac. »); in English « RF5000012 - refund due: $12.35 in
    /// Cash. ». Amounts and methods as the post returns them (<c>TransactionResponse.refund</c>), in the screen's language.
    /// </summary>
    public static string DoneNotice(TransactionResponse done, ScreenFormat format)
    {
        ArgumentNullException.ThrowIfNull(done);
        ArgumentNullException.ThrowIfNull(format);
        string number = done.Transaction?.ReceiptNumber ?? string.Empty;
        HistoryRefundBreakdown refund = done.Refund ?? new HistoryRefundBreakdown();
        // Credit on the customer's stored-value card: nothing to give back at the counter, the card and the amount are enough.
        if (RefundCreditOffer.CreditDone(number, refund, format) is { } credited) return credited;
        bool english = format.Culture.TwoLetterISOLanguageName == "en";
        // A line given away: nothing goes back, and no method is named.
        if (refund.Tenders.Count == 0 && refund.Total is not { Cents: > 0 })
        {
            return english
                ? $"{(number.Length == 0 ? "Refund" : number)}: nothing to give back."
                : $"{(number.Length == 0 ? "Remboursement" : number)} : rien à rendre.";
        }
        IEnumerable<string> parts = refund.Tenders.Count == 1
            ? [Part(format.Money(refund.Total), refund.Tenders[0].DisplayName, english)]
            : refund.Tenders.Select(tender => Part(format.Money(tender.Amount), tender.DisplayName, english));
        string joined = string.Join(english ? " and " : " et ", parts);
        return english
            ? $"{(number.Length == 0 ? "Refund due" : number + " - refund due")}: {joined}."
            : $"{(number.Length == 0 ? "Remboursement" : number)} : rendre {joined}.";
    }

    private static string Part(string amount, string method, bool english) => english ? $"{amount} in {method}" : $"{amount} en {method}";

    private RefundTransactionRequest Request(IReadOnlyList<RefundPick> picks, string? methodCode, bool returnToInventory, string reason, bool moneyBack)
    {
        ArgumentNullException.ThrowIfNull(picks);
        RefundTransactionRequest request = new()
        {
            OriginalTransactionId = Sale.TransactionId,
            MethodCode = methodCode ?? string.Empty,
            // Give the money back through the sale's methods even though the company credits a card (the right is checked again by the server).
            MoneyBack = moneyBack,
            Reason = reason ?? string.Empty,
            ReturnToInventory = returnToInventory,
        };
        request.Lines.AddRange(picks.Select(Selection));
        return request;
    }

    /// <summary>The remainder left as is goes exact (<c>rest</c>, four decimals for bulk items): the line closes, with no leftover.</summary>
    private static RefundLineSelection Selection(RefundPick pick) => pick.Quantity is { } quantity
        ? new RefundLineSelection { LineId = pick.LineId, Quantity = SaleUnits.Of(quantity) }
        : new RefundLineSelection { LineId = pick.LineId, Rest = true };
}

/// <summary>A line to refund: its id (<c>TransactionLine.line_id</c>) and the typed quantity; null = all that remains of it.</summary>
public sealed record RefundPick(string LineId, decimal? Quantity);
