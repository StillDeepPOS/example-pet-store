using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>What the screen says about a finished sale, never more than what the printer accepted.</summary>
public static class SaleWords
{
    /// <summary>Wait for a sale's prints: beyond it, the screen says the print is not confirmed.</summary>
    public static readonly TimeSpan PrintingWait = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The sale and its print: <paramref name="sent"/> stays null while the printer has not answered. A driver may accept
    /// without printing anything, a PDF printer without a file: the post says sent, not printed.
    /// </summary>
    public static string Printing(string sold, bool prints, bool? sent, bool tickets, Lang lang) => (prints, sent) switch
    {
        (false, _) => sold,
        (true, null) => $"{sold} {(tickets ? lang.L("Billets et reçu à l'impression.", "Tickets and receipt printing.") : lang.L("Reçu à l'impression.", "Receipt printing."))}",
        (true, true) => $"{sold} {(tickets ? lang.L("Billets et reçu envoyés à l'imprimante.", "Tickets and receipt sent to the printer.") : lang.L("Reçu envoyé à l'imprimante.", "Receipt sent to the printer."))}",
        (true, false) => $"{sold} {lang.L("Impression non confirmée.", "Printing not confirmed.")}",
    };

    /// <summary>
    /// What the post did with the receipt, according to <c>PrintingSalePrints.state</c>: SENT, passed to the printer;
    /// NO_PRINTER, no printer bound to the post, nothing came out on paper (the duplicate or the email stay offered), without
    /// it being a failure; any other state, print not confirmed, to report.
    /// </summary>
    public static (string Text, bool Problem) Printed(string sold, PrintingState state, bool tickets, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(lang);
        return state switch
        {
            PrintingState.Sent => (Printing(sold, true, true, tickets, lang), false),
            PrintingState.NoPrinter => ($"{sold} {lang.L("Aucune imprimante au poste : le reçu n'est pas imprimé.", "No printer at this register: the receipt is not printed.")}", false),
            _ => (Printing(sold, true, false, tickets, lang), true),
        };
    }
    /// <summary>
    /// What the post printed for the sale, once its prints are done (<c>PrintingService.GetSalePrints</c>, wait): <c>SENT</c>,
    /// the receipt went to the printer; <c>duplicate_available</c>, its duplicate can be asked for. Without a sale
    /// (<paramref name="transactionId"/> empty): all the post's prints still on their way.
    /// </summary>
    public static async Task<PrintingSalePrints> PrintedAsync(IntelligenceClient client, string transactionId)
    {
        ArgumentNullException.ThrowIfNull(client);
        return await client.Printing.GetSalePrintsAsync(new PrintingSalePrintsRequest { TransactionId = transactionId, Wait = true },
            deadline: DateTime.UtcNow.Add(PrintingWait)).ResponseAsync.ConfigureAwait(true);
    }
}
