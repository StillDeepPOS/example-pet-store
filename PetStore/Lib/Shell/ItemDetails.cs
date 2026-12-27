using System.Globalization;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// An item's detail asked before it is added (weight, open price, rental: due date and deposit), in the store's time. One
/// single way for the Sale screen and for Rent in the Rentals tab: the rental is the same line of the shared cart, paid at
/// the register. The amount stays the engine's; the screen only passes the due date and deposit entered.
/// </summary>
public static class ItemDetails
{
    /// <summary>Add to send, without cart or answers (set by <c>SaleCart.ChangeAsync</c>); null if the dialog is closed.</summary>
    public static async Task<AddItemRequest?> AskAsync(PosContext context, Product product)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(product);
        PostScreen screen = context.Screen;
        SessionClock clock = await screen.Client.SessionClock.GetClockAsync(new SessionClockRequest());
        DateTime today = PetNames.TodayOf(clock).ToDateTime(TimeOnly.MinValue);
        DateTime now = clock.UtcNow is { } utc ? screen.Format.Wall(utc) : today;
        if (await context.ShowDialogAsync<ItemOptionsDialog.Details>(new ItemOptionsDialog(context, product, now)) is not { } details) return null;
        AddItemRequest add = new()
        {
            ProductId = product.ProductId,
            Quantity = SaleUnits.Of(details.Quantity),
            Note = details.Note ?? string.Empty,
        };
        if (details.UnitPriceCents is { } price) add.UnitPriceOverride = new Money { Cents = price };
        if (details.RentalDue is { } due)
        {
            SessionToUtcResponse instant = await screen.Client.SessionClock.ToUtcAsync(new SessionToUtcRequest
            {
                Walls = { due.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) },
                Source = SessionTimeSource.Post,
            });
            add.RentalDueAt = instant.Instants.FirstOrDefault();
            add.RentalDeposit = new Money { Cents = details.RentalDepositCents };
        }
        return add;
    }
}
