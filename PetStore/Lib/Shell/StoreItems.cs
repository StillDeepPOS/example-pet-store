using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>The tiles follow the server's prices.</summary>
public static class StoreItems
{
    /// <summary>Screen message: a price changed while items are already in the cart at the old one.</summary>
    public static string PricesMoved(Lang lang)
    {
        ArgumentNullException.ThrowIfNull(lang);
        return lang.L("Un prix a changé au catalogue : vérifiez les articles déjà au panier.",
            "A price changed in the catalog: check the items already in the cart.");
    }

    /// <summary>Screen message: the lines behind are brought back to the catalogue price by the post (<c>RepriceLine</c>).</summary>
    public static string Repriced(Lang lang)
    {
        ArgumentNullException.ThrowIfNull(lang);
        return lang.L("Articles remis au prix du catalogue.", "Items set back to the catalog price.");
    }

    /// <summary>
    /// The tiles must be read again: a price may have moved (<c>offline_copy_refreshed</c>, <c>prices_changed</c>). A price
    /// refusal (<see cref="PricesStale"/>) says so too, through a screen signal (<see cref="Stale"/>).
    /// </summary>
    public static bool MustReload(Event received) => received is { OfflineCopyRefreshed.PricesChanged: true };

    /// <summary>
    /// A cart line is no longer at the catalogue price, according to the post (<c>GetCart</c> with <c>compare_catalog</c>:
    /// <c>Cart.lines_behind_catalog</c>, even for an item missing from the tiles read again). The re-read copy also changes with
    /// stock, so after every sale: only this gap deserves the notice.
    /// </summary>
    public static bool CartBehind(Cart? compared) => compared is { LinesBehindCatalog: > 0 };

    /// <summary>Offline, the copy returns every category of the level: an empty category's chip does not show, as online.</summary>
    public static bool Holds(Category category) => category.ProductCount > 0 || category.ChildCount > 0;

    /// <summary>Signal from the sale screen to itself: the tiles are stale, they are read again as after a refreshed copy.</summary>
    public static Event Stale { get; } = new() { OfflineCopyRefreshed = new OfflineCopyRefreshedEvent { Changed = { "catalog" }, PricesChanged = true } };

    /// <summary>The server refuses a price: the tiles are read again and the cart is compared with the catalogue, its lines behind offered for repricing.</summary>
    public static bool PricesStale(RpcException problem) => Refusal.Of(problem).Code == "sale_price_mismatch";
}
