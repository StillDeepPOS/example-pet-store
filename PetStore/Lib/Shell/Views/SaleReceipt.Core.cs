using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the receipt screen (<see cref="SaleReceipt"/>) makes to the POS core. No display code here. The receipt
/// printed after a sale is the post's own work; this only prints it again.
/// </summary>
public sealed class SaleReceiptCore(PostScreen screen)
{
    /// <summary>Prints the receipt of a sale again: a gift receipt (no prices) or the merchant's copy when asked.</summary>
    public async Task PrintAsync(string transactionId, ReceiptFormat format, bool merchantCopy)
        => await screen.Client.Receipt.EmitReceiptAsync(new EmitReceiptRequest
        {
            TransactionId = transactionId,
            Channel = ReceiptChannel.Printer,
            Format = format,
            IsDuplicate = merchantCopy,
        });
}
