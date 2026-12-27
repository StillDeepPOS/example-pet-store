using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// An animal opened after « Afficher la suite », then released or edited, stayed shown with its old state, the gallery
/// being re-read only from its first page. It is now re-read from its page's cursor.
/// </summary>
public sealed class PetPagesTests
{
    private static readonly Guid Page2 = Guid.Parse("019a0000-0000-7000-8000-0000000d0025");
    private static readonly Guid Moka = Guid.Parse("019a0000-0000-7000-8000-0000000d0001");
    private static readonly Guid Velours = Guid.Parse("019a0000-0000-7000-8000-0000000d0030");

    private static PetPage First => new([new PetView { Id = Moka, Name = "Moka", SaleState = PetSaleState.ForSale, SalePriceCents = 42500 }], Page2);

    [Fact]
    public async Task A_released_animal_of_page_two_shows_available_without_releaseAsync()
    {
        List<Guid?> asked = [];
        PetView? fresh = await PetPages.ReadAgainAsync(Velours, Page2, First, after =>
        {
            asked.Add(after);
            return Task.FromResult(new PetPage([new PetView { Id = Velours, Name = "Velours", SaleState = PetSaleState.ForSale, SalePriceCents = 24999 }], null));
        });
        Assert.NotNull(fresh);
        Assert.Equal(PetSaleState.ForSale, fresh.SaleState);
        Assert.Null(fresh.ReservationId);
        Assert.Equal([Page2], asked);
    }

    [Fact]
    public async Task An_edited_animal_of_page_two_shows_its_new_feeAsync()
    {
        PetView? fresh = await PetPages.ReadAgainAsync(Velours, Page2, First,
            _ => Task.FromResult(new PetPage([new PetView { Id = Velours, Name = "Velours", SaleState = PetSaleState.ForSale, SalePriceCents = 19999 }], null)));
        Assert.Equal(19999L, fresh?.SalePriceCents);
    }

    [Fact]
    public async Task An_animal_of_the_first_page_reads_no_other_pageAsync()
    {
        PetView? fresh = await PetPages.ReadAgainAsync(Moka, null, First, _ => throw new InvalidOperationException("page lue pour rien"));
        Assert.Equal("Moka", fresh?.Name);
    }

    [Fact]
    public async Task An_animal_pushed_further_is_followed_a_few_pages_then_given_upAsync()
    {
        int reads = 0;
        PetView? found = await PetPages.ReadAgainAsync(Velours, Page2, First, _ =>
        {
            reads++;
            return Task.FromResult(reads == 2
                ? new PetPage([new PetView { Id = Velours, Name = "Velours" }], null)
                : new PetPage([], Guid.NewGuid()));
        });
        Assert.Equal(2, reads);
        Assert.NotNull(found);

        reads = 0;
        PetView? gone = await PetPages.ReadAgainAsync(Velours, Page2, First, _ => { reads++; return Task.FromResult(new PetPage([], Guid.NewGuid())); });
        Assert.Null(gone);
        Assert.Equal(PetPages.MaxPages, reads);
    }

}
