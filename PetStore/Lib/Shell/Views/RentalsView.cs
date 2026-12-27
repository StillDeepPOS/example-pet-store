using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Rentals tab: the sale screen (<see cref="SaleView"/>, the same as the Sale tab) with Rent and Return
/// (<see cref="RentalsPanel"/>) in place of the catalogue. A rental is a line of the shared sale.
/// </summary>
[SignedInPage]
public sealed class RentalsView : PosView
{
    private readonly RentalsPanel _rentals;
    private readonly SaleView _sale;

    public RentalsView(PosContext context) : base(context)
    {
        _rentals = new RentalsPanel(context);
        _sale = new SaleView(context, productKind: null, showcase: _rentals);
        _rentals.Sale = _sale;
        Content = _sale;
    }

    public override async Task ShownAsync()
    {
        await _sale.ShownAsync();
        await _rentals.ShownAsync();
    }

    public override void Hidden()
    {
        _sale.Hidden();
        _rentals.Hidden();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sale.Dispose();
            _rentals.Dispose();
        }
        base.Dispose(disposing);
    }
}
