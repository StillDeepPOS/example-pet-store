using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the Rentals panel (<see cref="RentalsPanel"/>) makes to the POS core. No display code here. A rental is a
/// line of the shared sale: renting adds it through the sale screen, returning goes through <c>RentalService.ReturnRental</c>.
/// </summary>
public sealed class RentalsCore(PostScreen screen, SaleCart cart)
{
    /// <summary>One page of rentals in the chosen scope (out, late, all).</summary>
    public async Task<ListRentalsResponse> RentalsAsync(RentalScope scope, int pageSize)
        => await screen.Client.Rental.ListRentalsAsync(new ListRentalsRequest
        {
            Scope = scope,
            Pagination = new Pagination { Page = 1, PageSize = pageSize },
        });

    /// <summary>Records a return; the core gives back the deposit to return and the late fees to charge.</summary>
    public async Task<RentalResponse> ReturnAsync(ReturnRentalRequest command)
        => await screen.Client.Rental.ReturnRentalAsync(command);

    /// <summary>
    /// The sale's customer; an empty id removes it. <paramref name="create"/> opens a sale when there is none. False when
    /// an extension's question was abandoned.
    /// </summary>
    public async Task<bool> SetCustomerAsync(string memberId, bool create)
        => await cart.ChangeAsync((cartId, answers) => screen.Client.Sales.AssociateMemberAsync(new AssociateMemberRequest
        {
            CartId = cartId,
            MemberId = memberId,
            Answers = { answers },
        }).ResponseAsync, create) is not null;
}
