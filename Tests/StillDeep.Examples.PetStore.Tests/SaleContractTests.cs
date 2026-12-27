using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// What the post's sale reads from the contract without a UI: the cart's price gap told by
/// the post, the store's day, a discount's typed amount. The screens themselves are checked by running the posts.
/// </summary>
public sealed class SaleContractTests
{
    /// <summary>
    /// Only a line the post says is behind the catalogue (<c>lines_behind_catalog</c> of <c>GetCart</c> with
    /// <c>compare_catalog</c>) gets the notice; the screen compares no amount.
    /// </summary>
    [Fact]
    public void Only_a_real_price_gap_warns_the_cashier()
    {
        Cart behind = new() { LinesBehindCatalog = 1 };
        behind.Lines.Add(new CartLine { ProductId = "42", ItemKind = "product", CatalogPriceChanged = true });
        Assert.True(StoreItems.CartBehind(behind));
        Assert.False(StoreItems.CartBehind(new Cart { Lines = { new CartLine { ProductId = "42", ItemKind = "product" } } }));
        Assert.False(StoreItems.CartBehind(null));
    }

    [Fact]
    public void The_tiles_reload_on_a_price_change_only()
    {
        Assert.True(StoreItems.MustReload(StoreItems.Stale));
        Assert.False(StoreItems.MustReload(new Event { OfflineCopyRefreshed = new OfflineCopyRefreshedEvent { Changed = { "stock" } } }));
        Assert.False(StoreItems.MustReload(new Event { Notice = new NoticeEvent { Code = "scan_not_found" } }));
    }

    /// <summary>The store's day is the post's; without a known time zone, the UTC day of its time.</summary>
    [Fact]
    public void The_store_day_comes_from_the_post()
    {
        Timestamp lateUtc = Timestamp.FromDateTime(new DateTime(2026, 11, 14, 3, 30, 0, DateTimeKind.Utc));
        Assert.Equal(new DateOnly(2026, 11, 13), PetNames.TodayOf(new SessionClock { BusinessDay = "2026-11-13", UtcNow = lateUtc }));
        Assert.Equal(new DateOnly(2026, 11, 14), PetNames.TodayOf(new SessionClock { UtcNow = lateUtc }));
    }

    /// <summary>A typed amount goes as is to the contract, in cents; the engine says what it takes off.</summary>
    [Fact]
    public void A_typed_amount_reaches_the_contract_in_cents()
    {
        DiscountEntry entry = DiscountEntry.Amount(500);
        SalePreviewDiscountRequest preview = entry.Preview("019a0000-0000-7000-8000-0000000c0001", null);
        Assert.Equal(0, preview.PercentMillionths);
        Assert.Equal(500, preview.FixedAmount.Cents);
        ApplyDiscountRequest apply = entry.Apply("019a0000-0000-7000-8000-0000000c0001", null, "Client fidèle");
        Assert.Equal(DiscountKind.FixedAmount, apply.OverrideKind);
        Assert.Equal(500, apply.OverrideFixedAmount.Cents);
        Assert.Equal(string.Empty, apply.AppliedToLineId);
    }
}
