using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Adoption tab: the sale screen (<see cref="SaleView"/>, the same as the Sale tab) with the animals' gallery
/// (<see cref="AdoptionGallery"/>) in place of the catalogue. Same cart, same discounts, same payment, same receipt: an
/// adoption is a line of the shared sale, grouped separately in the cart.
/// </summary>
[SignedInPage]
public sealed class AdoptionView : PosView
{
    private readonly AdoptionGallery _gallery;
    private readonly SaleView _sale;

    public AdoptionView(PosContext context) : base(context)
    {
        _gallery = new AdoptionGallery(context);
        _sale = new SaleView(context, productKind: null, showcase: _gallery);
        Content = _sale;
    }

    public override async Task ShownAsync()
    {
        await _sale.ShownAsync();
        await _gallery.ShownAsync();
    }

    public override void Hidden()
    {
        _sale.Hidden();
        _gallery.Hidden();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sale.Dispose();
            _gallery.Dispose();
        }
        base.Dispose(disposing);
    }
}
