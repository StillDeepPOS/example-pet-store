using Grpc.Core;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Product to attach to a message: a scanned or typed code (SKU, barcode, scale label) names its item
/// (<c>CatalogService.GetItem</c>); otherwise the text is searched among active items (<c>SearchProducts</c>, one page of 30),
/// in the screen's language (<c>x-display-locale</c>). Never touches the sale.
/// </summary>
public static class ChatProductSearch
{
    /// <summary>Items shown by a search, like the register.</summary>
    private const int PageSize = 30;

    /// <summary>
    /// What <paramref name="codeOrWords"/> names. A code found as is, or a search that returns a single item whose SKU or barcode
    /// is the typed text, is picked right away (<see cref="ChatProductsFound.Picked"/>). Throws <see cref="RpcException"/> when
    /// the post does not answer.
    /// </summary>
    public static async Task<ChatProductsFound> FindAsync(PostScreen screen, string? codeOrWords, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(screen);
        string text = (codeOrWords ?? string.Empty).Trim();
        if (text.Length == 0) return ChatProductsFound.None;
        bool code = !text.Contains(' ', StringComparison.Ordinal);
        if (code)
        {
            try
            {
                Product exact = await screen.Client.Catalog.GetItemAsync(new GetItemRequest { Sku = text, Barcode = text }, cancellationToken: ct).ResponseAsync.ConfigureAwait(true);
                return new ChatProductsFound([exact], exact);
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
            {
                // No item under this code: the text is searched in the names.
            }
        }
        SearchProductsResponse page = await screen.Client.Catalog.SearchProductsAsync(new SearchProductsRequest
        {
            Query = text,
            OnlyActive = true,
            Pagination = new Pagination { Page = 1, PageSize = PageSize },
        }, cancellationToken: ct).ResponseAsync.ConfigureAwait(true);
        Product? picked = code && page.Items.Count == 1 && (page.Items[0].Barcode == text || page.Items[0].Sku == text) ? page.Items[0] : null;
        return new ChatProductsFound([.. page.Items], picked);
    }
}

/// <summary>Items found for a message, and the one the scan names with no choice to make (null: the employee chooses).</summary>
public sealed record ChatProductsFound(IReadOnlyList<Product> Found, Product? Picked)
{
    public static ChatProductsFound None { get; } = new([], null);
}
