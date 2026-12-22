using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the Invoices tab (<see cref="HistoryView"/>) makes to the POS core itself. The invoice search
/// (<see cref="InvoiceSearch"/>) and refunds (<see cref="RefundDraft"/>) have their own classes. No display code here.
/// </summary>
public sealed class HistoryCore(PostScreen screen)
{
    /// <summary>One sale with its lines, as the post reads it; null when the server does not know it.</summary>
    public async Task<Transaction?> SaleAsync(string transactionId)
    {
        try
        {
            return (await screen.Client.Sales.GetTransactionAsync(new GetTransactionRequest { TransactionId = transactionId })).Transaction;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>Prints the receipt of a sale again; a gift receipt leaves the prices out.</summary>
    public async Task PrintReceiptAsync(string transactionId, bool gift)
        => await screen.Client.Receipt.EmitReceiptAsync(new EmitReceiptRequest
        {
            TransactionId = transactionId,
            Channel = ReceiptChannel.Printer,
            Format = gift ? ReceiptFormat.Gift : ReceiptFormat.Default,
        });
}
