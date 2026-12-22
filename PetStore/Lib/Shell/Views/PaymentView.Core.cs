using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the payment screen (<see cref="PaymentView"/>) makes to the POS core, apart from paying, finalizing and
/// reserving, which the post's sale already does (<see cref="SaleCart"/>). No display code here. A refusal comes back as an
/// <c>RpcException</c> that the screen puts into words.
/// </summary>
public sealed class PaymentCore(PostScreen screen, SaleCart cart)
{
    /// <summary>What the core suggests for the balance: even share, maximum number of shares, cash bills.</summary>
    public async Task<PreviewTenderResponse> PreviewTenderAsync(PreviewTenderRequest request)
        => await screen.Client.Sales.PreviewTenderAsync(request);

    /// <summary>The payment method is kept on the cart before paying: the balance is read under it (cash rounding).</summary>
    public Task<CartResponse?> SelectMethodAsync(string methodCode)
        => cart.ChangeAsync((cartId, _) => screen.Client.Sales.SelectPaymentMethodAsync(
            new SelectPaymentMethodRequest { CartId = cartId, MethodCode = methodCode }).ResponseAsync);

    /// <summary>An abandoned choice: the previous method comes back, with the cash rounding it carried.</summary>
    public Task<CartResponse?> RestoreMethodAsync(string previousMethodCode)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Billing.RestorePaymentMethodAsync(
            new BillingRestorePaymentMethodRequest { CartId = cartId, PreviousMethodCode = previousMethodCode, Answers = { answers } }).ResponseAsync);

    /// <summary>Removes the payments already taken on the cart.</summary>
    public Task<CartResponse?> ClearPaymentsAsync()
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.ClearPaymentsAsync(
            new GetCartRequest { CartId = cartId, Answers = { answers } }).ResponseAsync);

    /// <summary>Leaves payment and goes back to the sale.</summary>
    public Task<CartResponse?> CancelPaymentAsync()
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.CancelPaymentAsync(
            new GetCartRequest { CartId = cartId, Answers = { answers } }).ResponseAsync);

    /// <summary>Locations (kennels, cages) already occupied by a stay.</summary>
    public async Task<IReadOnlyList<StayOccupiedLocation>> OccupiedLocationsAsync()
        => (await screen.Client.Stay.ListOccupiedLocationsAsync(new StayOccupiedLocationsRequest())).Items;
}
