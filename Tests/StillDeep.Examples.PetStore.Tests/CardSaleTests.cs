using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Store card sold from the catalogue (<see cref="CardSale"/>): what prevents the sale is said before the amount,
/// with the right reason, and a scanned card (code or SKU) goes through the card sale like its tile.
/// </summary>
public sealed class CardSaleTests
{
    private const string Member = "019a0000-0000-7000-8000-0000000c0101";

    private static CustomerCardOffer Offer(bool requiresMember = false, int tiers = 1)
    {
        CustomerCardOffer offer = new() { ProductId = "41", DisplayName = "Carte de fidélité", RequiresMember = requiresMember };
        for (int i = 0; i < tiers; i++) offer.PurchaseTiers.Add(new CustomerCardTier { TierId = (31 + i).ToString(System.Globalization.CultureInfo.InvariantCulture) });
        return offer;
    }

    [Fact]
    public void A_card_missing_from_the_offers_is_not_for_sale_here()
        => Assert.Equal(CardSaleProblem.NotForSale, CardSale.Check(null, Member));

    [Fact]
    public void An_offer_without_tiers_is_a_matter_of_role_not_of_the_register()
        => Assert.Equal(CardSaleProblem.NotAllowed, CardSale.Check(Offer(tiers: 0), Member));

    [Fact]
    public void A_card_for_a_customer_is_refused_before_the_amount_on_a_sale_without_customer()
    {
        Assert.Equal(CardSaleProblem.NeedsCustomer, CardSale.Check(Offer(requiresMember: true), null));
        Assert.Equal(CardSaleProblem.NeedsCustomer, CardSale.Check(Offer(requiresMember: true), string.Empty));
        Assert.Equal(CardSaleProblem.None, CardSale.Check(Offer(requiresMember: true), Member));
    }

    [Fact]
    public void A_card_on_sale_to_this_employee_goes_to_the_amount()
        => Assert.Equal(CardSaleProblem.None, CardSale.Check(Offer(tiers: 3), null));

    [Fact]
    public void A_scanned_card_goes_through_the_card_sale_and_other_reads_do_not()
    {
        ScanResult card = new() { Found = true, Product = new ScanProduct { Product = new Product { ProductId = "41", ProductKind = CardSale.ProductKind } } };
        Assert.True(CardSale.IsCardRead(card));

        ScanResult item = new() { Found = true, Product = new ScanProduct { Product = new Product { ProductId = "7", ProductKind = "article" } } };
        Assert.False(CardSale.IsCardRead(item));

        ScanResult offered = new() { Found = true, Product = new ScanProduct { OfferedToCart = true, Product = new Product { ProductId = "41", ProductKind = CardSale.ProductKind } } };
        Assert.False(CardSale.IsCardRead(offered));

        Assert.False(CardSale.IsCardRead(new ScanResult { Found = false }));
    }

    [Fact]
    public void Only_a_category_holding_nothing_but_cards_moves_to_the_cards_tab()
    {
        Product[] read =
        [
            new() { ProductId = "41", ProductKind = CardSale.ProductKind, CategoryId = "9" },
            new() { ProductId = "42", ProductKind = "boutique", CategoryId = "3" },
            new() { ProductId = "43", ProductKind = CardSale.ProductKind, CategoryId = string.Empty },
            new() { ProductId = "44", ProductKind = CardSale.ProductKind, CategoryId = "5" },
        ];
        Dictionary<string, int> cards = CardSale.Categories(read);
        Assert.True(CardSale.OnlyCards(new Category { CategoryId = "9", ProductCount = 1 }, cards));
        // A card among other items, or a category with subcategories: the chip stays.
        Assert.False(CardSale.OnlyCards(new Category { CategoryId = "5", ProductCount = 4 }, cards));
        Assert.False(CardSale.OnlyCards(new Category { CategoryId = "9", ProductCount = 1, ChildCount = 2 }, cards));
        Assert.False(CardSale.OnlyCards(new Category { CategoryId = "3", ProductCount = 1 }, cards));
    }
}
