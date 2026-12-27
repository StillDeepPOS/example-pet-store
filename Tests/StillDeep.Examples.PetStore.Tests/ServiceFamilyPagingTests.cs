using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>Bookable services are read to the last page: a service past 100 stays in its schedule.</summary>
public sealed class ServiceFamilyPagingTests
{
    private static SearchProductsResponse Page(int count, long total)
    {
        SearchProductsResponse page = new() { PageInfo = new PageInfo { TotalItems = total } };
        page.Items.AddRange(Enumerable.Range(0, count).Select(n => new Product { ProductId = n.ToString(System.Globalization.CultureInfo.InvariantCulture) }));
        return page;
    }

    [Theory]
    [InlineData(100, 250, 100, true)]
    [InlineData(100, 250, 200, true)]
    [InlineData(50, 250, 250, false)]
    [InlineData(100, 100, 100, false)]
    [InlineData(100, 0, 100, true)]
    [InlineData(0, 0, 0, false)]
    public void Pages_are_read_until_the_last_one(int onPage, long total, int read, bool more)
        => Assert.Equal(more, ServiceFamilies.HasMore(Page(onPage, total), read));
}
