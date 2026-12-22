using StillDeep.Intelligence.Contracts.V1;

namespace SimplePetStore.Core;

/// <summary>
/// What the store sells: categories and products, in the screen language, with the price of the moment
/// (<c>Product.PriceNow</c>) computed by the engine.
/// </summary>
public sealed class Catalog(StillDeepPost post)
{
    private const int PageSize = 200;

    /// <summary>Categories of the catalog (<c>CatalogService.ListCategories</c>).</summary>
    public async Task<IReadOnlyList<Category>> CategoriesAsync()
        => (await post.Client.Catalog.ListCategoriesAsync(new ListCategoriesRequest())).Items;

    /// <summary>
    /// Active products of a category (all categories when <paramref name="categoryId"/> is empty), filtered by
    /// <paramref name="search"/> (name, SKU or barcode) by the engine (<c>CatalogService.SearchProducts</c>).
    /// <para>
    /// Sold elsewhere in this example, so not listed here: animals (the Adoption tab), customer cards, rentals and bookable
    /// services (they need a card tier, rental dates or an appointment). The engine would refuse them as plain items anyway.
    /// </para>
    /// </summary>
    public async Task<IReadOnlyList<Product>> ProductsAsync(string categoryId, string search)
    {
        // Every page: a long category is listed whole (a simple list, no paging on screen).
        List<Product> found = [];
        for (int number = 1; ; number++)
        {
            SearchProductsResponse page = await post.Client.Catalog.SearchProductsAsync(new SearchProductsRequest
            {
                CategoryId = categoryId,
                Query = search,
                OnlyActive = true,
                MenuOnly = true,
                Pagination = new Pagination { Page = number, PageSize = PageSize },
            });
            found.AddRange(page.Items);
            if (page.Items.Count == 0 || number >= (page.PageInfo?.TotalPages ?? 1)) break;
        }
        HashSet<string> animals = await post.Adoption.AnimalProductIdsAsync();
        return [.. found.Where(p => p.ProductKind is not ("system" or "carte")
            && p.SaleKind != "rental"
            && !(p.ProductKind == "service" && p.IsBookable)
            && !animals.Contains(p.ProductId))];
    }

    /// <summary>Price to show for a product: the engine's price of the moment, per sale unit for bulk items.</summary>
    public string PriceText(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (product.PricingKind == PricingKind.Variable) return string.Empty; // open price: typed by the employee, the engine checks it
        string price = post.Format.Money(product.PriceNow ?? product.BasePrice);
        return string.IsNullOrEmpty(product.SaleUnit) ? price : price + " / " + product.SaleUnit;
    }
}
