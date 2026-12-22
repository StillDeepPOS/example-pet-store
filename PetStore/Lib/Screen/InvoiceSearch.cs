using Google.Protobuf.Collections;
using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Invoice history search through the contract (<c>SalesService.SearchTransactions</c>, one page of 100). A complete sale
/// document number (<c>ScanService.ParseCode</c>: « RE5000123 », a ticket « BI5000100-2-1 ») is searched over all dates,
/// by the invoice of its sale; any other text (end of the number, customer's name or phone) is searched over the period,
/// whose bounds are the post's midnights returned by it (<see cref="AgendaDays"/>). No rule here: the code's form and the
/// instants come from the post.
/// </summary>
public static class InvoiceSearch
{
    /// <summary>Invoices per page, like the register's history (the post's ceiling).</summary>
    public const int PageSize = 100;

    /// <summary>Quantity prefix outside 1 to 999 (« 0*... »): refused as a code, the text stays a search.</summary>
    private const string QuantityInvalid = "quantity_invalid";

    /// <param name="text">Typed or scanned text; empty = every invoice of the period.</param>
    /// <param name="from">First day of the period, included; null = no start.</param>
    /// <param name="to">Last day of the period, included; null = no end.</param>
    public static async Task<InvoiceSearchResult> SearchAsync(PostScreen screen, string? text, DateTime? from, DateTime? to, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(screen);
        string typed = (text ?? string.Empty).Trim();
        string? invoice = typed.Length == 0 ? null : await InvoiceOfAsync(screen, typed, ct).ConfigureAwait(false);
        SearchTransactionsRequest request = new() { Pagination = new Pagination { Page = 1, PageSize = PageSize } };
        if (invoice is not null)
        {
            request.InvoiceNumber = invoice;
        }
        else
        {
            request.Query = typed;
            if (from is { } first && to is { } last)
            {
                (request.DateFrom, request.DateTo) = await AgendaDays.WindowAsync(screen, first, last.Date.AddDays(1), ct).ConfigureAwait(false);
            }
            else if (from is { } start)
            {
                request.DateFrom = await AgendaDays.StartAsync(screen, start, ct).ConfigureAwait(false);
            }
            else if (to is { } end)
            {
                request.DateTo = await AgendaDays.StartAsync(screen, end.Date.AddDays(1), ct).ConfigureAwait(false);
            }
        }
        SearchTransactionsResponse page = await screen.Client.Sales.SearchTransactionsAsync(request, cancellationToken: ct).ResponseAsync.ConfigureAwait(false);
        return new InvoiceSearchResult(invoice is not null, page.Items);
    }

    /// <summary>Invoice of the sale document typed or scanned; null for a text that is not one (name, end of number).</summary>
    private static async Task<string?> InvoiceOfAsync(PostScreen screen, string typed, CancellationToken ct)
    {
        try
        {
            ScanParsedCode parsed = await screen.Client.Scan.ParseCodeAsync(new ScanParseCodeRequest { Text = typed }, cancellationToken: ct)
                .ResponseAsync.ConfigureAwait(false);
            return parsed.Document is { InvoiceNumber.Length: > 0 } document ? document.InvoiceNumber : null;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument || Refusal.Of(ex).Code == QuantityInvalid)
        {
            // Text that does not read as a code (too long, control characters, quantity prefix): words to search.
            return null;
        }
    }
}

/// <summary>Invoices found; <see cref="Invoice"/>: a complete number was searched, without the dates.</summary>
public sealed record InvoiceSearchResult(bool Invoice, RepeatedField<TransactionSummary> Items);
