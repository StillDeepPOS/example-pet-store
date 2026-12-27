using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the sale screen (<see cref="SaleView"/>, both files) makes to the POS core: catalogue reads, scans and cart
/// gestures. No display code here. A cart gesture goes through the post's sale (<see cref="SaleCart.ChangeAsync"/>): it
/// creates the cart when asked, replays the gesture with the answer to an extension's question, and shows the cart the core
/// returns. A refusal comes back as an <c>RpcException</c> that the screen puts into words.
/// </summary>
public sealed class SaleCore(PostScreen screen, SaleCart cart)
{
    // ---- Catalogue --------------------------------------------------------------------------------------------------------

    /// <summary>One catalogue item by id.</summary>
    public async Task<Product> ItemAsync(string productId)
        => await screen.Client.Catalog.GetItemAsync(new GetItemRequest { ProductId = productId });

    /// <summary>One catalogue item by SKU (the post's miscellaneous item, for instance).</summary>
    public async Task<Product> ItemBySkuAsync(string sku)
        => await screen.Client.Catalog.GetProductBySkuAsync(new GetProductRequest { Sku = sku });

    /// <summary>The catalogue's categories.</summary>
    public async Task<ListCategoriesResponse> CategoriesAsync()
        => await screen.Client.Catalog.ListCategoriesAsync(new ListCategoriesRequest());

    /// <summary>
    /// One page of active menu items matching <paramref name="query"/>, in a category (or all) and of a product kind
    /// (« service » at the grooming salon, empty at the store).
    /// </summary>
    public async Task<SearchProductsResponse> SearchAsync(string? query, string? categoryId, string? productKind, int pageSize)
        => await screen.Client.Catalog.SearchProductsAsync(new SearchProductsRequest
        {
            Query = query ?? string.Empty,
            CategoryId = categoryId ?? string.Empty,
            ProductKind = productKind ?? string.Empty,
            OnlyActive = true,
            MenuOnly = true,
            Pagination = new Pagination { Page = 1, PageSize = pageSize },
        });

    /// <summary>The customer's pet records (Pets extension documents).</summary>
    public async Task<ListDocumentsResponse> PetsOfAsync(Guid memberId)
        => await screen.Client.Document.ListDocumentsAsync(new ListDocumentsRequest { TypeCode = PetsExtension.Pet, MemberId = ContractIds.Text(memberId) });

    // ---- Scans ------------------------------------------------------------------------------------------------------------

    /// <summary>A code typed in the scan box: it goes through the same door as a scanner read.</summary>
    public async Task<ScanResult> SubmitScanAsync(string code, string? productKind)
        => await screen.Client.Scan.SubmitAsync(new ScanSubmitRequest { Code = code, Source = ScanSource.Manual, ProductKind = productKind ?? string.Empty });

    /// <summary>Applies a scan to the cart (with the answers already given to its questions).</summary>
    public async Task<ScanResult> ApplyScanAsync(ScanApplyRequest request)
        => await screen.Client.Scan.ApplyToCartAsync(request);

    /// <summary>Forgets the quantity announced for the next item (« 12* »).</summary>
    public async Task<ScanInputState> ForgetNextQuantityAsync()
        => await screen.Client.Scan.SetNextQuantityAsync(new ScanSetNextQuantityRequest());

    // ---- Cart gestures ----------------------------------------------------------------------------------------------------

    /// <summary>Adds an item; the cart is created when needed.</summary>
    public Task<CartResponse?> AddAsync(AddItemRequest item)
        => cart.ChangeAsync((cartId, answers) =>
        {
            AddItemRequest add = item.Clone();
            add.CartId = cartId;
            add.Answers.Add(answers);
            return screen.Client.Sales.AddItemAsync(add).ResponseAsync;
        }, create: true);

    /// <summary>The sale's customer; an empty id removes it. Setting a customer creates the cart when needed.</summary>
    public Task<CartResponse?> SetCustomerAsync(string memberId)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.AssociateMemberAsync(
            new AssociateMemberRequest { CartId = cartId, MemberId = memberId, Answers = { answers } }).ResponseAsync, create: memberId.Length > 0);

    /// <summary>A line's own customer; an empty id gives the line back to the sale's customer.</summary>
    public Task<CartResponse?> SetLineCustomerAsync(string lineId, string memberId)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.SetLineMemberAsync(new SetLineMemberRequest
        {
            CartId = cartId,
            LineId = lineId,
            MemberId = memberId,
            Answers = { answers },
        }).ResponseAsync);

    /// <summary>The pet of a line (or of the whole sale when <paramref name="lineId"/> is null); an empty id removes it.</summary>
    public Task<CartResponse?> SetPetAsync(string? lineId, string documentId, string label)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.SetSubjectAsync(new SetSubjectRequest
        {
            CartId = cartId,
            LineId = lineId ?? string.Empty,
            DocumentId = documentId,
            Label = label,
            Answers = { answers },
        }).ResponseAsync);

    /// <summary>Answers a question an extension left on the cart or on a line.</summary>
    public Task<CartResponse?> ResolveAsync(Interaction question, string value)
        => cart.ChangeAsync((cartId, _) => screen.Client.Sales.ResolveInteractionAsync(new ResolveInteractionRequest
        {
            CartId = cartId,
            Code = question.Code,
            TargetKind = question.TargetKind,
            LineId = question.LineId,
            Value = value,
        }).ResponseAsync);

    /// <summary>New quantity of a line.</summary>
    public Task<CartResponse?> SetQuantityAsync(string lineId, decimal units)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.UpdateQuantityAsync(
            new UpdateQuantityRequest { CartId = cartId, LineId = lineId, NewQuantity = SaleUnits.Of(units), Answers = { answers } }).ResponseAsync);

    /// <summary>Removes a line.</summary>
    public Task<CartResponse?> RemoveLineAsync(string lineId)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.RemoveLineAsync(
            new RemoveLineRequest { CartId = cartId, LineId = lineId, Answers = { answers } }).ResponseAsync);

    /// <summary>A line's note.</summary>
    public Task<CartResponse?> SetNoteAsync(string lineId, string note)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.UpdateLineNoteAsync(
            new UpdateLineNoteRequest { CartId = cartId, LineId = lineId, Note = note, Answers = { answers } }).ResponseAsync);

    /// <summary>What the typed discount would take off, as the core computes it.</summary>
    public async Task<SalePreviewDiscountResponse> PreviewDiscountAsync(DiscountEntry entry, string? lineId)
        => await screen.Client.Sales.PreviewDiscountAsync(entry.Preview(cart.CartId, lineId));

    /// <summary>Applies a discount to the cart (<paramref name="lineId"/> null) or to a line.</summary>
    public Task<CartResponse?> ApplyDiscountAsync(DiscountEntry entry, string? lineId, string reason)
        => cart.ChangeAsync((cartId, answers) =>
        {
            ApplyDiscountRequest apply = entry.Apply(cartId, lineId, reason);
            apply.Answers.Add(answers);
            return screen.Client.Sales.ApplyDiscountAsync(apply).ResponseAsync;
        });

    /// <summary>Removes one discount.</summary>
    public Task<CartResponse?> RemoveDiscountAsync(string discountId)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.RemoveDiscountAsync(
            new RemoveDiscountRequest { CartId = cartId, DiscountId = discountId, Answers = { answers } }).ResponseAsync);

    /// <summary>The cart moves to payment; an extension may ask a question first.</summary>
    public Task<CartResponse?> BeginPaymentAsync()
        => cart.ChangeAsync((cartId, answers) =>
            screen.Client.Sales.BeginPaymentAsync(new BeginPaymentRequest { CartId = cartId, Answers = { answers } }).ResponseAsync);

    /// <summary>Prints the bill before payment (original, revised or copy, as the post decides).</summary>
    public async Task<PrintingBillResponse> PrintBillAsync()
        => await screen.Client.Printing.PrintBillAsync(new PrintingBillRequest { CartId = cart.CartId });
}
