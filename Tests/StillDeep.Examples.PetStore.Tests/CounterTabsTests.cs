using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Items that have their own top tab (bookable services: Grooming, Walks; rentals: Rentals) leave
/// the Sale tab: no tile, no search, no category chip. The Rentals (Rent, Return) and Walks tabs serve them.
/// </summary>
public sealed class CounterTabsTests
{
    private static Product Item(string category, string kind, bool bookable = false, string saleKind = "purchase")
        => new() { ProductId = Guid.NewGuid().ToString("N")[..6], CategoryId = category, ProductKind = kind, IsBookable = bookable, SaleKind = saleKind };

    private static Category Chip(string id, int children = 0) => new() { CategoryId = id, ProductCount = 1, ChildCount = children };

    [Fact]
    public void Grooming_services_only_lose_their_chip_and_a_real_grooming_product_brings_it_back()
    {
        List<Product> menu = [.. Enumerable.Range(0, 5).Select(_ => Item("toilettage", "service", bookable: true)), Item("chien", "boutique")];
        Assert.False(CounterItems.Chip(Chip("toilettage"), CounterItems.TabOnlyCategories(menu)));
        Assert.True(CounterItems.Chip(Chip("chien"), CounterItems.TabOnlyCategories(menu)));

        menu.Add(Item("toilettage", "boutique"));
        Assert.True(CounterItems.Chip(Chip("toilettage"), CounterItems.TabOnlyCategories(menu)));
    }

    [Fact]
    public void Walk_and_rental_categories_make_no_chip_but_a_parent_category_stays()
    {
        Product[] menu = [Item("promenade", "service", bookable: true), Item("location", "boutique", saleKind: "rental")];
        HashSet<string> tabOnly = CounterItems.TabOnlyCategories(menu);
        Assert.False(CounterItems.Chip(Chip("promenade"), tabOnly));
        Assert.False(CounterItems.Chip(Chip("location"), tabOnly));
        Assert.True(CounterItems.Chip(Chip("location", children: 2), tabOnly));
    }

    [Fact]
    public void Only_bookable_services_and_rentals_belong_to_a_top_tab()
    {
        Assert.True(CounterItems.OwnTab(Item("x", "service", bookable: true)));
        Assert.True(CounterItems.OwnTab(Item("x", "boutique", saleKind: "rental")));
        Assert.False(CounterItems.OwnTab(Item("x", "service")));
        Assert.False(CounterItems.OwnTab(Item("x", "boutique")));
    }

}
