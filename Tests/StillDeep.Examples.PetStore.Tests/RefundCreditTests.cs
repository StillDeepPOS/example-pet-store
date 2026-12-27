using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Handing over a refund when the company credits a stored-value card: what the post's preview says (the customer's card,
/// a new card, fallback to the sale's methods), the screen's words in French and English, how the money is given
/// back, the sale date and days elapsed, and the notice of the credit recorded. Nothing is computed here: the choice comes
/// from the post.
/// </summary>
public sealed class RefundCreditTests
{
    private static ScreenFormat French => new();

    private static ScreenFormat English => new() { Culture = CultureInfo.GetCultureInfo("en-CA") };

    private static Money Cents(long cents) => new() { Cents = cents, CurrencyCode = "CAD" };

    [Fact]
    public void The_preview_tells_which_card_receives_the_credit()
    {
        RefundCreditOffer own = RefundCreditOffer.Of(new HistoryRefundBreakdown { CreditCardCode = "FC5000123" })!;
        RefundCreditOffer fresh = RefundCreditOffer.Of(new HistoryRefundBreakdown { CreditNewCardProductId = "41" })!;

        Assert.True(own.Credits);
        Assert.False(own.NewCard);
        Assert.Equal("Crédit sur la carte à monnaie FC5000123", own.CreditLabel(english: false));
        Assert.Equal("Credit on money card FC5000123", own.CreditLabel(english: true));
        Assert.True(fresh.Credits);
        Assert.True(fresh.NewCard);
        Assert.Equal("Nouvelle carte à monnaie", fresh.CreditLabel(english: false));
        Assert.Equal("New money card", fresh.CreditLabel(english: true));
        Assert.Contains("Marie Tremblay", own.CreditDetail(english: false, "Marie Tremblay"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_company_that_gives_the_money_back_offers_no_credit()
    {
        Assert.Null(RefundCreditOffer.Of(null));
        Assert.Null(RefundCreditOffer.Of(new HistoryRefundBreakdown { Total = Cents(1235) }));
    }

    [Theory]
    [InlineData("no_customer", "Cette vente n'a pas de client", "This sale has no customer")]
    [InlineData("no_card_product", "Aucun modèle de carte à monnaie", "No money card product")]
    [InlineData("no_card_method", "Le mode carte à monnaie est désactivé", "The money card payment method is turned off")]
    public void A_fallback_to_the_sale_methods_is_told_in_one_sentence(string fallback, string french, string english)
    {
        RefundCreditOffer offer = RefundCreditOffer.Of(new HistoryRefundBreakdown { CreditFallback = fallback })!;

        Assert.False(offer.Credits);
        Assert.StartsWith(french, offer.FallbackText(english: false), StringComparison.Ordinal);
        Assert.StartsWith(english, offer.FallbackText(english: true), StringComparison.Ordinal);
    }

    [Fact]
    public void Giving_the_money_back_says_how_the_engine_splits_it()
    {
        Assert.Equal("Par les modes de paiement de la vente.", RefundCreditOffer.MoneyBackChoiceDetail(english: false));
        Assert.Equal("By the original payment methods.", RefundCreditOffer.MoneyBackChoiceDetail(english: true));
        Assert.StartsWith("Le comptant d'abord", RefundCreditOffer.MoneyBackDetail(english: false), StringComparison.Ordinal);
    }

    [Fact]
    public void The_screen_shows_the_sale_date_and_the_days_since()
    {
        Transaction sale = new() { FinalizedAt = Timestamp.FromDateTime(new DateTime(2026, 11, 12, 15, 0, 0, DateTimeKind.Utc)) };
        DateTime now = new(2026, 11, 26, 15, 0, 0, DateTimeKind.Utc);

        Assert.Equal("Vente du 12 nov. 2026, il y a 14 jours", RefundCreditOffer.SaleAge(sale, French, now));
        Assert.Equal("Sold Nov 12, 2026, 14 days ago", RefundCreditOffer.SaleAge(sale, English, now));
        Assert.Equal("Sold Nov 12, 2026, 14 days ago", RefundCreditOffer.SaleAge(sale, French, now, english: true));
        Assert.Equal("Vente du 12 nov. 2026, aujourd'hui", RefundCreditOffer.SaleAge(sale, French, new DateTime(2026, 11, 12, 20, 0, 0, DateTimeKind.Utc)));
        Assert.Equal("Vente du 12 nov. 2026, il y a 1 jour", RefundCreditOffer.SaleAge(sale, French, new DateTime(2026, 11, 13, 1, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(string.Empty, RefundCreditOffer.SaleAge(new Transaction(), French, now));
    }

    [Fact]
    public void A_refund_credited_to_a_card_names_the_card()
    {
        TransactionResponse own = new()
        {
            Transaction = new Transaction { ReceiptNumber = "RF5000012" },
            Refund = new HistoryRefundBreakdown
            {
                Total = Cents(1235),
                CreditCardCode = "FC5000123",
                Tenders = { new HistoryRefundTender { MethodCode = "card_money", DisplayName = "Carte monnaie", Amount = Cents(1235) } },
            },
        };
        TransactionResponse fresh = new()
        {
            Transaction = new Transaction { ReceiptNumber = "RF5000013" },
            Refund = new HistoryRefundBreakdown { Total = Cents(500), CreditNewCardProductId = "41" },
        };

        Assert.Equal($"RF5000012 : {French.Cents(1235)} crédités sur la carte à monnaie FC5000123.", RefundDraft.DoneNotice(own, French));
        Assert.Equal("RF5000012: $12.35 credited to money card FC5000123.", RefundDraft.DoneNotice(own, English));
        Assert.Equal($"RF5000013 : {French.Cents(500)} crédités sur une nouvelle carte à monnaie.", RefundDraft.DoneNotice(fresh, French));
    }
}
