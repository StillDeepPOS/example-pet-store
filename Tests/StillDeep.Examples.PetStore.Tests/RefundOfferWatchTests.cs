using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// What the refund dialog knows of the company's offer: unknown until a default preview
/// has answered, learned from the first that answers, never from a preview sent with a method or money_back, and a stale
/// reply (another choice or another preview since) is never read with the current choice.
/// </summary>
public sealed class RefundOfferWatchTests
{
    private static HistoryRefundBreakdown ToCard(string code) => new() { Total = new Money { Cents = 1235 }, CreditCardCode = code };

    private static HistoryRefundBreakdown ByCash() => new()
    {
        Total = new Money { Cents = 1235 },
        Tenders = { new HistoryRefundTender { MethodCode = "cash", Amount = new Money { Cents = 1235 } } },
    };

    [Fact]
    public void An_unanswered_preview_leaves_the_offer_unknown_until_a_default_preview_answers()
    {
        RefundOfferWatch watch = new();

        Assert.True(watch.Read(watch.Begin(string.Empty, false, hasLines: true), (HistoryRefundBreakdown?)null));
        Assert.False(watch.Known);
        Assert.False(watch.Credits);
        Assert.True(watch.Read(watch.Begin(string.Empty, false, hasLines: false), ByCash()));
        Assert.False(watch.Known);

        Assert.True(watch.Read(watch.Begin(string.Empty, false, hasLines: true), ToCard("FC5000123")));
        Assert.True(watch.Known);
        Assert.True(watch.Credits);
        Assert.Equal("FC5000123", watch.Offer!.CardCode);
    }

    [Fact]
    public void A_money_back_answer_in_flight_when_the_choice_goes_back_to_the_credit_is_never_read()
    {
        RefundOfferWatch watch = new();
        watch.Read(watch.Begin(string.Empty, false, hasLines: true), ToCard("FC5000123"));

        RefundOfferWatch.Ticket moneyBack = watch.Begin(string.Empty, moneyBack: true, hasLines: true);
        watch.Invalidate();

        Assert.False(watch.Read(moneyBack, ByCash()));
        Assert.True(watch.Credits);
        // Even read in time, a « give the money back » reply says nothing about the offer.
        Assert.True(watch.Read(watch.Begin(string.Empty, moneyBack: true, hasLines: true), ByCash()));
        Assert.True(watch.Read(watch.Begin("cash", false, hasLines: true), ByCash()));
        Assert.True(watch.Credits);
    }

    [Fact]
    public void An_older_preview_answered_after_a_newer_one_is_ignored()
    {
        RefundOfferWatch watch = new();
        RefundOfferWatch.Ticket older = watch.Begin(string.Empty, false, hasLines: true);
        RefundOfferWatch.Ticket newer = watch.Begin(string.Empty, false, hasLines: true);

        Assert.True(watch.Read(newer, ToCard("FC5000123")));
        Assert.False(watch.Read(older, ByCash()));
        Assert.Equal("FC5000123", watch.Offer!.CardCode);
    }

    [Fact]
    public void A_later_default_preview_updates_the_offer()
    {
        RefundOfferWatch watch = new();
        watch.Read(watch.Begin(string.Empty, false, hasLines: true), ToCard("FC5000123"));

        watch.Read(watch.Begin(string.Empty, false, hasLines: true), ByCash());

        Assert.True(watch.Known);
        Assert.False(watch.Credits);
        Assert.Null(watch.Offer);
    }

    /// <summary>
    /// Default preview refused by the engine: not a failure. The dialog shows the refusal with its text, without an offer, and lets
    /// the employee confirm (choosing another method remains); a preview that answers later makes the offer known and clears the refusal.
    /// </summary>
    [Fact]
    public void A_default_preview_refused_by_the_engine_keeps_the_confirmation()
    {
        RefundOfferWatch watch = new();

        Assert.True(watch.Read(watch.Begin(string.Empty, false, hasLines: true), new RefundProbe(RefundTerms.Refused, null, "Les modes de la vente ne couvrent pas ce remboursement.")));

        Assert.Equal(RefundTerms.Refused, watch.State);
        Assert.True(watch.Answered);
        Assert.False(watch.Known);
        Assert.Null(watch.Offer);
        Assert.Equal("Le poste a refusé l'aperçu : Les modes de la vente ne couvrent pas ce remboursement.", watch.Note(false));
        watch.Read(watch.Begin(string.Empty, false, hasLines: true), ToCard("FC5000123"));
        Assert.True(watch.Credits);
        Assert.Empty(watch.Note(false));
    }

    /// <summary>An extension question before the preview: confirming stays possible, so the Ask callback can answer it.</summary>
    [Fact]
    public void A_question_before_the_default_preview_leaves_the_confirmation_reachable()
    {
        RefundOfferWatch watch = new();

        watch.Read(watch.Begin(string.Empty, false, hasLines: true), new RefundProbe(RefundTerms.Asked));

        Assert.True(watch.Answered);
        Assert.Equal("An extension has a question before the preview: it will be asked when you confirm.", watch.Note(true));
    }

    /// <summary>A known offer stays when a later preview is refused or unanswered; a dropped link never changes the state.</summary>
    [Fact]
    public void A_known_offer_stays_through_a_later_refusal_or_link_down()
    {
        RefundOfferWatch watch = new();
        watch.Read(watch.Begin(string.Empty, false, hasLines: true), new RefundProbe(RefundTerms.Unknown));
        Assert.False(watch.Answered);
        watch.Read(watch.Begin(string.Empty, false, hasLines: true), ToCard("FC5000123"));

        watch.Read(watch.Begin(string.Empty, false, hasLines: true), new RefundProbe(RefundTerms.Refused, null, "Refus."));
        watch.Read(watch.Begin(string.Empty, false, hasLines: true), new RefundProbe(RefundTerms.Unknown));

        Assert.True(watch.Credits);
        Assert.Equal("FC5000123", watch.Offer!.CardCode);
    }
}
