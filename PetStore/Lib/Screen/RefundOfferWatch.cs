using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// What the refund dialog knows of the company's offer (credit on a stored-value card, or the sale's methods), read from its
/// default previews (with neither a method nor money_back, with lines). Four states (<see cref="RefundTerms"/>): nothing, the
/// link being cut (the dialog shows neither credit nor the sale's methods and does not refund); the offer; an engine refusal
/// (told with its text, the choice of another method and confirmation remain); an extension's question (confirmation asks
/// it). Each preview goes with a ticket that keeps the choice sent; its answer is read with that choice, never the current
/// one, and a stale ticket (another preview or another choice since) is ignored.
/// </summary>
public sealed class RefundOfferWatch
{
    private int _seq;

    /// <summary>What the last default preview said; <see cref="RefundTerms.Unknown"/> until one has answered.</summary>
    public RefundTerms State { get; private set; }

    /// <summary>The engine's refusal text when <see cref="State"/> is <see cref="RefundTerms.Refused"/>.</summary>
    public string Refusal { get; private set; } = string.Empty;

    /// <summary>A default preview has answered: <see cref="Offer"/> tells what the company does.</summary>
    public bool Known => State == RefundTerms.Known;

    /// <summary>The post has answered (offer, refusal or question): the dialog allows confirming.</summary>
    public bool Answered => State != RefundTerms.Unknown;

    /// <summary>Credit or fallback told by the last default preview; null: the sale's methods (or nothing known).</summary>
    public RefundCreditOffer? Offer { get; private set; }

    /// <summary>The company credits a card (offer known).</summary>
    public bool Credits => Known && Offer is { Credits: true };

    /// <summary>A preview goes out: its ticket keeps the choice sent (<paramref name="methodCode"/>, <paramref name="moneyBack"/>).</summary>
    public Ticket Begin(string? methodCode, bool moneyBack, bool hasLines) => new(++_seq, methodCode ?? string.Empty, moneyBack, hasLines);

    /// <summary>The choice changed: any preview still in flight is worth nothing.</summary>
    public void Invalidate() => _seq++;

    /// <summary>The answer of a preview (null: no answer); false when its ticket is stale.</summary>
    public bool Read(Ticket ticket, HistoryRefundBreakdown? plan)
        => Read(ticket, plan is null ? new RefundProbe(RefundTerms.Unknown) : new RefundProbe(RefundTerms.Known, plan));

    /// <summary>
    /// The classified answer of a preview: false when its ticket is stale (nothing is read). A default answer, with lines,
    /// makes the offer known; a refusal or a question is recorded while the offer is not known (a known offer stays: the
    /// preview will tell the refusal); a cut link changes nothing. A preview with a method or money_back does not touch the offer.
    /// </summary>
    public bool Read(Ticket ticket, RefundProbe probe)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ArgumentNullException.ThrowIfNull(probe);
        if (ticket.Seq != _seq) return false;
        if (!ticket.HasLines || !ticket.IsDefault) return true;
        switch (probe.Terms)
        {
            case RefundTerms.Known when RefundCreditOffer.TryRead(probe.Refund, true, out RefundCreditOffer? offer):
                Offer = offer;
                State = RefundTerms.Known;
                Refusal = string.Empty;
                break;
            case RefundTerms.Refused or RefundTerms.Asked when State != RefundTerms.Known:
                Offer = null;
                State = probe.Terms;
                Refusal = probe.Refusal;
                break;
        }
        return true;
    }

    /// <summary>What the dialog says of a refusal (the engine's text) or of a question; empty otherwise.</summary>
    public string Note(bool english) => State switch
    {
        RefundTerms.Refused => RefundCreditOffer.RefusedText(english, Refusal),
        RefundTerms.Asked => RefundCreditOffer.AskedText(english),
        _ => string.Empty,
    };

    /// <summary>A preview in flight: its number and the choice sent.</summary>
    public sealed record Ticket(int Seq, string MethodCode, bool MoneyBack, bool HasLines)
    {
        /// <summary>Sent with the company's choice: neither a method nor money_back.</summary>
        public bool IsDefault => MethodCode.Length == 0 && !MoneyBack;
    }
}
