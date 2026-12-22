using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>The pet store's two service schedules: the grooming salon and dog walking.</summary>
public enum ServiceFamily
{
    Grooming,
    Walks,
}

/// <summary>
/// Which service goes in which schedule: walking is the catalogue's « Promenade » service category (named in the window's
/// language: « Dog walking » in English); any other bookable service belongs to the salon. A service added in the Admin
/// to this category shows up by itself in the walk schedule.
/// </summary>
public static class ServiceFamilies
{
    private static readonly HashSet<string> s_walkCategory = new(["Promenade", "Dog walking"], StringComparer.OrdinalIgnoreCase);

    public static bool Holds(this ServiceFamily family, Product service)
    {
        ArgumentNullException.ThrowIfNull(service);
        return s_walkCategory.Contains(service.CategoryName.Trim()) == (family == ServiceFamily.Walks);
    }

    /// <summary>All the catalogue's bookable services, page by page, in the contract's order.</summary>
    public static async Task<List<Product>> BookableAsync(PostScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        List<Product> services = [];
        for (int number = 1; ; number++)
        {
            SearchProductsResponse page = await screen.Client.Catalog.SearchProductsAsync(new SearchProductsRequest
            {
                ProductKind = "service",
                OnlyBookableServices = true,
                OnlyActive = true,
                Pagination = new Pagination { Page = number, PageSize = PageSize },
            });
            services.AddRange(page.Items);
            if (!HasMore(page, services.Count)) return services;
        }
    }

    internal const int PageSize = 100;

    /// <summary>A full page below the announced total (or without a total) calls the next; a short page is the last.</summary>
    internal static bool HasMore(SearchProductsResponse page, int read)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page.Items.Count < PageSize) return false;
        long total = page.PageInfo?.TotalItems ?? 0;
        return total <= 0 || read < total;
    }
}
