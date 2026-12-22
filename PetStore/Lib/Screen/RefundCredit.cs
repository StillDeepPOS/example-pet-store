using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Where the money of a refund goes when the screen names no method, as the post tells it in its preview
/// (<c>HistoryRefundBreakdown.credit_card_code</c>, <c>credit_new_card_product_id</c>, <c>credit_fallback</c>): as credit on
/// the customer's stored-value card (theirs, or a new card), or through the sale's methods with the reason for the fallback
/// when the company credits a card. The choice comes from the company's setting (<c>system_setting.refund_tender</c>), read by
/// the server; nothing is decided here.
/// </summary>
public sealed record RefundCreditOffer(string CardCode, bool NewCard, string Fallback)
{
    /// <summary>Server fallback: the sale has no customer.</summary>
    public const string NoCustomer = "no_customer";

    /// <summary>Server fallback: no stored-value card model is set.</summary>
    public const string NoCardProduct = "no_card_product";

    /// <summary>Server fallback: the stored-value card method is disabled.</summary>
    public const string NoCardMethod = "no_card_method";

    /// <summary>The company credits a customer's stored-value card: giving the money back is the exception.</summary>
    public bool Credits => CardCode.Length > 0 || NewCard;

    /// <summary>
    /// Read from a preview with no method named that has at least one line. Null: the company gives the money back through the
    /// sale's methods (its default), or the preview said nothing.
    /// </summary>
    public static RefundCreditOffer? Of(HistoryRefundBreakdown? refund)
    {
        if (refund is null) return null;
        bool newCard = refund.CreditCardCode.Length == 0 && refund.CreditNewCardProductId.Length > 0;
        if (refund.CreditCardCode.Length == 0 && !newCard && refund.CreditFallback.Length == 0) return null;
        return new RefundCreditOffer(refund.CreditCardCode, newCard, refund.CreditFallback);
    }

    /// <summary>The default choice: « Crédit sur la carte à monnaie FC5000123 » or « Nouvelle carte à monnaie ».</summary>
    public string CreditLabel(bool english) => NewCard
        ? english ? "New money card" : "Nouvelle carte à monnaie"
        : english ? $"Credit on money card {CardCode}" : $"Crédit sur la carte à monnaie {CardCode}";

    /// <summary>Detail under the credit choice: where the card goes and what there is no need to do at the counter.</summary>
    public string CreditDetail(bool english, string? customer)
    {
        string who = string.IsNullOrWhiteSpace(customer) ? (english ? "the customer" : "le client") : customer.Trim();
        if (NewCard)
        {
            return english
                ? $"A new money card for {who} receives the whole refund; nothing to give back at the counter."
                : $"Une nouvelle carte à monnaie au nom de {who} reçoit tout le remboursement ; rien à rendre au comptoir.";
        }
        return english
            ? $"The card of {who} receives the whole refund; nothing to give back at the counter."
            : $"La carte de {who} reçoit tout le remboursement ; rien à rendre au comptoir.";
    }

    /// <summary>
    /// The company credits a card, but this sale falls back to the sale's methods: why, in one sentence. Null without a
    /// fallback.
    /// </summary>
    public string? FallbackText(bool english) => Fallback switch
    {
        NoCustomer => english
            ? "This sale has no customer: the money goes back to the original payment methods instead of a money card."
            : "Cette vente n'a pas de client : l'argent revient par les modes de la vente plutôt que sur une carte à monnaie.",
        NoCardProduct => english
            ? "No money card product is set for the company: the money goes back to the original payment methods."
            : "Aucun modèle de carte à monnaie n'est réglé pour la compagnie : l'argent revient par les modes de la vente.",
        NoCardMethod => english
            ? "The money card payment method is turned off: the money goes back to the original payment methods."
            : "Le mode carte à monnaie est désactivé : l'argent revient par les modes de la vente.",
        "" => null,
        _ => english
            ? "The money goes back to the original payment methods instead of a money card."
            : "L'argent revient par les modes de la vente plutôt que sur une carte à monnaie.",
    };

    /// <summary>
    /// No preview has answered yet: the screen does not know whether the money will go on a stored-value card or through the
    /// sale's methods, so it shows neither and waits for a new try.
    /// </summary>
    public static string UnknownText(bool english) => english
        ? "The register has not said yet where the money goes (money card or original payment methods)."
        : "Le poste n'a pas encore dit où ira l'argent (carte à monnaie ou modes de la vente).";

    /// <summary>The button that asks for the preview again.</summary>
    public static string RetryLabel(bool english) => english ? "Try again" : "Réessayer";

    /// <summary>The engine refused the default preview: its text; the employee chooses another method or confirms anyway.</summary>
    public static string RefusedText(bool english, string refusal) => english
        ? $"The register refused the preview: {refusal}"
        : $"Le poste a refusé l'aperçu : {refusal}";

    /// <summary>An extension asks a question before the preview: it will be asked at confirmation.</summary>
    public static string AskedText(bool english) => english
        ? "An extension has a question before the preview: it will be asked when you confirm."
        : "Une extension a une question avant l'aperçu : elle sera posée à la confirmation.";

    /// <summary>Why confirmation is disabled until the preview has answered.</summary>
    public static string UnknownRefundReason(bool english) => english
        ? "Refund available once the register says where the money goes."
        : "Remboursement possible quand le poste a dit où ira l'argent.";

    /// <summary>
    /// The offer read from a preview that answered, sent with neither a method nor <c>money_back</c> (the company's choice); null
    /// for any other preview: it says nothing about the offer.
    /// </summary>
    public static bool TryRead(HistoryRefundBreakdown? refund, bool defaultChoice, out RefundCreditOffer? offer)
    {
        offer = refund is not null && defaultChoice ? Of(refund) : null;
        return refund is not null && defaultChoice;
    }

    /// <summary>The choice that gives the money back instead of the credit.</summary>
    public static string MoneyBackLabel(bool english) => english ? "Give the money back" : "Rendre l'argent";

    /// <summary>Why « Rendre l'argent » is disabled: the role of the shift's employee does not have the right (told by the post).</summary>
    public static string MoneyBackDenied(bool english) => english
        ? "Giving the money back instead of the card credit requires the \"Refund by another method\" permission (sales.refund_other_method)."
        : "Rendre l'argent plutôt que créditer la carte exige la permission « Rembourser par un autre mode » (sales.refund_other_method).";

    /// <summary>Under « Rendre l'argent »: how the money comes back.</summary>
    public static string MoneyBackChoiceDetail(bool english) => english ? "By the original payment methods." : "Par les modes de paiement de la vente.";

    /// <summary>
    /// When the clerk gives the money back: the engine splits it as without the setting (the contract's <c>money_back</c>), and
    /// an online payment comes back through its provider.
    /// </summary>
    public static string MoneyBackDetail(bool english) => english
        ? "Cash first, each method at most what it received; a payment taken online goes back through its provider."
        : "Le comptant d'abord, chaque mode au plus ce qu'il a reçu ; un paiement pris en ligne est remboursé par son fournisseur.";

    /// <summary>
    /// Sale date and days elapsed, in the post's wall-clock time: « Vente du 12 nov. 2026, il y a 14 jours ». Helps the
    /// employee decide; no delay rule here.
    /// </summary>
    public static string SaleAge(Transaction sale, ScreenFormat format, DateTime utcNow, bool? english = null)
    {
        ArgumentNullException.ThrowIfNull(sale);
        ArgumentNullException.ThrowIfNull(format);
        if ((sale.FinalizedAt ?? sale.OpenedAt) is not { } at) return string.Empty;
        bool en = english ?? format.Culture.TwoLetterISOLanguageName == "en";
        CultureInfo culture = (format.Culture.TwoLetterISOLanguageName == "en") == en ? format.Culture : CultureInfo.GetCultureInfo(en ? "en-CA" : "fr-CA");
        DateTime sold = format.Wall(at);
        int days = Math.Max(0, (format.Wall(Timestamp.FromDateTime(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc))).Date - sold.Date).Days);
        string date = sold.ToString(en ? "MMM d, yyyy" : "d MMM yyyy", culture);
        string ago = days switch
        {
            0 => en ? "today" : "aujourd'hui",
            1 => en ? "1 day ago" : "il y a 1 jour",
            _ => en
                ? string.Create(CultureInfo.InvariantCulture, $"{days} days ago")
                : string.Create(CultureInfo.InvariantCulture, $"il y a {days} jours"),
        };
        return en ? $"Sold {date}, {ago}" : $"Vente du {date}, {ago}";
    }

    /// <summary>
    /// The refund recorded as credit: « RF5000012 : 12,35 $ crédités sur la carte à monnaie FC5000123. ». Null when the money
    /// was given back.
    /// </summary>
    public static string? CreditDone(string? number, HistoryRefundBreakdown refund, ScreenFormat format)
    {
        ArgumentNullException.ThrowIfNull(refund);
        ArgumentNullException.ThrowIfNull(format);
        if (refund.CreditCardCode.Length == 0 && refund.CreditNewCardProductId.Length == 0) return null;
        bool english = format.Culture.TwoLetterISOLanguageName == "en";
        string who = string.IsNullOrWhiteSpace(number) ? (english ? "Refund" : "Remboursement") : number;
        string amount = format.Money(refund.Total);
        if (refund.CreditCardCode.Length > 0)
        {
            return english
                ? $"{who}: {amount} credited to money card {refund.CreditCardCode}."
                : $"{who} : {amount} crédités sur la carte à monnaie {refund.CreditCardCode}.";
        }
        return english
            ? $"{who}: {amount} credited to a new money card."
            : $"{who} : {amount} crédités sur une nouvelle carte à monnaie.";
    }
}

/// <summary>
/// What the default preview (with neither a method nor <c>money_back</c>) said: the company's offer (<see cref="Known"/>),
/// an engine refusal with its text (<see cref="Refused"/>), an extension's question (<see cref="Asked"/>), or nothing, the
/// link being cut (<see cref="Unknown"/>). Only the last one blocks the refund: a refusal keeps the choice of another method,
/// a question is asked at confirmation.
/// </summary>
public enum RefundTerms
{
    Unknown,
    Known,
    Refused,
    Asked,
}

/// <summary>The answer of a default preview, classified (<see cref="RefundTerms"/>); <paramref name="Refusal"/>: the refusal's text.</summary>
public sealed record RefundProbe(RefundTerms Terms, HistoryRefundBreakdown? Refund = null, string Refusal = "")
{
    /// <summary>Link cut (post unreachable, timeout): nothing is known. Any other refusal comes from the engine and says why.</summary>
    public static RefundProbe Of(Grpc.Core.RpcException exception, Func<Grpc.Core.RpcException, string> explain)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(explain);
        return StillDeep.Intelligence.Client.Refusal.Of(exception).LinkDown ? new(RefundTerms.Unknown) : new(RefundTerms.Refused, null, explain(exception));
    }

    /// <summary>An answer from the post: an extension's question, or the preview.</summary>
    public static RefundProbe Of(HistoryRefundPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        return preview.Question is not null ? new(RefundTerms.Asked) : new(RefundTerms.Known, preview.Refund);
    }

    /// <summary>Sends the default preview and classifies its answer.</summary>
    public static async Task<RefundProbe> RunAsync(Func<Task<HistoryRefundPreview>> preview, Func<Grpc.Core.RpcException, string> explain)
    {
        ArgumentNullException.ThrowIfNull(preview);
        try
        {
            return Of(await preview().ConfigureAwait(true));
        }
        catch (Grpc.Core.RpcException ex)
        {
            return Of(ex, explain);
        }
    }
}
