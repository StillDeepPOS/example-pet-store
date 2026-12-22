using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Items that have their own tab at the top: a bookable service (Grooming, Walks) is taken in the agenda, a rental
/// (Rentals) is rented and returned in its tab. The Sale screen shows them neither as tiles nor in search, and a category
/// that has only such items gets no chip there. A real product added later to the category (shampoo, brush) brings it
/// back. The code read by the scanner always goes through the engine.
/// </summary>
public static class CounterItems
{
    /// <summary>Menu items read per page to sort the categories.</summary>
    internal const int PageSize = 200;

    /// <summary>Item served by its top tab, not by the Sale screen.</summary>
    public static bool OwnTab(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);
        return (product.ProductKind == "service" && product.IsBookable) || IsRental(product);
    }

    /// <summary>Rented (not sold) item: it goes out through Rent in the Rentals tab.</summary>
    public static bool IsRental(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);
        return product.SaleKind == "rental";
    }

    /// <summary>Categories whose items read all have their own tab: they get no chip in the Sale screen.</summary>
    public static HashSet<string> TabOnlyCategories(IEnumerable<Product> menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        return [.. menu.Where(p => p.CategoryId.Length > 0).GroupBy(p => p.CategoryId, StringComparer.Ordinal)
            .Where(g => g.All(OwnTab)).Select(g => g.Key)];
    }

    /// <summary>Chip to show: a category with subcategories stays, even without items of its own.</summary>
    public static bool Chip(Category category, IReadOnlySet<string> tabOnly)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(tabOnly);
        return category.ChildCount > 0 || !tabOnly.Contains(category.CategoryId);
    }

    /// <summary>All the active menu items, page by page, in the contract's order.</summary>
    public static async Task<List<Product>> MenuAsync(PostScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        List<Product> menu = [];
        for (int number = 1; ; number++)
        {
            SearchProductsResponse page = await screen.Client.Catalog.SearchProductsAsync(new SearchProductsRequest
            {
                OnlyActive = true,
                MenuOnly = true,
                Pagination = new Pagination { Page = number, PageSize = PageSize },
            });
            menu.AddRange(page.Items);
            long total = page.PageInfo?.TotalItems ?? 0;
            if (page.Items.Count < PageSize || (total > 0 && menu.Count >= total)) return menu;
        }
    }
}
