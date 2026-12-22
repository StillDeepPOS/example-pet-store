using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// A store card touched in the catalogue (kind <c>carte</c>, e.g. a loyalty card): the engine refuses it as an item
/// (<c>card_sell_required</c>). It goes to the cart through the card sale (<c>CustomerCardService.SellCard</c>) with a tier
/// of its purchase grid; the card is created when the sale is paid.
/// </summary>
public static class CardSale
{
    /// <summary>Item kind of a store card.</summary>
    public const string ProductKind = "carte";

    /// <summary>Code of the tier question, asked by the screen itself (never sent to the engine).</summary>
    public const string TierQuestionCode = "card.tier";

    public static bool IsCard(Product product) => product?.ProductKind == ProductKind;

    /// <summary>
    /// A store card read (code or SKU typed): the post refuses it as an item (<c>card_sell_required</c>); the screen hands it to
    /// the card sale, like its tile, without showing the post's refusal.
    /// </summary>
    public static bool IsCardRead(ScanResult read)
        => read is { Found: true, DesignatesCase: ScanResult.DesignatesOneofCase.Product }
            && !read.Product.OfferedToCart && IsCard(read.Product.Product);

    /// <summary>
    /// The card's offer at the post; null when it is not for sale there. An offer without a tier remains: the card is for sale,
    /// but the shift's employee may not sell it (empty <c>purchase_tiers</c>), see <see cref="Check"/>.
    /// </summary>
    public static async Task<CustomerCardOffer?> OfferAsync(PostScreen screen, string productId)
    {
        ArgumentNullException.ThrowIfNull(screen);
        CustomerCardOffersResponse offers = await screen.Client.CustomerCard.ListCardOffersAsync(new CustomerCardOffersRequest()).ConfigureAwait(true);
        return offers.Items.FirstOrDefault(o => o.ProductId == productId);
    }

    /// <summary>Cards of the Cards tab: those for sale at the post that the shift's employee may sell (at least one tier).</summary>
    public static async Task<IReadOnlyList<CustomerCardOffer>> SellableAsync(PostScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        CustomerCardOffersResponse offers = await screen.Client.CustomerCard.ListCardOffersAsync(new CustomerCardOffersRequest()).ConfigureAwait(true);
        return [.. offers.Items.Where(o => o.PurchaseTiers.Count > 0)];
    }

    /// <summary>
    /// Number of store cards for sale per category (e.g. Loyalty: 1); see <see cref="OnlyCards"/>. Empty when the offers
    /// cannot be read: the chips stay, without a card tile.
    /// </summary>
    public static async Task<Dictionary<string, int>> CategoriesAsync(PostScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        try
        {
            CustomerCardOffersResponse offers = await screen.Client.CustomerCard.ListCardOffersAsync(new CustomerCardOffersRequest()).ConfigureAwait(true);
            Product[] cards = await Task.WhenAll(offers.Items.Select(o => o.ProductId).Distinct()
                .Select(id => screen.Client.Catalog.GetItemAsync(new GetItemRequest { ProductId = id }).ResponseAsync)).ConfigureAwait(true);
            return Categories(cards);
        }
        catch (Grpc.Core.RpcException)
        {
            return [];
        }
    }

    /// <summary>Store cards per category, among the items read.</summary>
    public static Dictionary<string, int> Categories(IEnumerable<Product> products)
        => products.Where(p => IsCard(p) && p.CategoryId.Length > 0).GroupBy(p => p.CategoryId).ToDictionary(g => g.Key, g => g.Count());

    /// <summary>
    /// A category that holds only store cards (no sub-category or other item): its cards are sold through the Cards tab, and its
    /// chip would only open an empty grid. A mixed category keeps its chip.
    /// </summary>
    public static bool OnlyCards(Category category, IReadOnlyDictionary<string, int> cards)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(cards);
        return category.ChildCount == 0 && cards.TryGetValue(category.CategoryId, out int count) && count >= category.ProductCount;
    }

    /// <summary>
    /// What prevents selling the card before asking for the amount: not for sale at this post, not allowed to the shift's
    /// employee, or a named card (<c>requires_member</c>) on a sale without a customer (<paramref name="memberId"/> empty).
    /// </summary>
    public static CardSaleProblem Check(CustomerCardOffer? offer, string? memberId)
    {
        if (offer is null) return CardSaleProblem.NotForSale;
        if (offer.PurchaseTiers.Count == 0) return CardSaleProblem.NotAllowed;
        if (offer.RequiresMember && string.IsNullOrEmpty(memberId)) return CardSaleProblem.NeedsCustomer;
        return CardSaleProblem.None;
    }

    /// <summary>Choice of the tier when the grid offers several: the screen's usual choice dialog asks it.</summary>
    public static Interaction TierQuestion(PostScreen screen, CustomerCardOffer offer, string prompt)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(offer);
        Interaction question = new()
        {
            Code = TierQuestionCode,
            Kind = InteractionKind.Choice,
            Required = true,
            Title = offer.DisplayName,
            Message = prompt,
        };
        foreach (CustomerCardTier tier in offer.PurchaseTiers)
        {
            string price = screen.Format.Money(tier.Price);
            question.Choices.Add(new InteractionChoice { Value = tier.TierId, Label = tier.Label.Length > 0 ? $"{tier.Label} · {price}" : price });
        }
        return question;
    }

    /// <summary>The tier goes to the cart (created when needed); false when an extension's question was abandoned.</summary>
    public static async Task<bool> SellAsync(SaleCart cart, CustomerCardOffer offer, string tierId)
    {
        ArgumentNullException.ThrowIfNull(cart);
        ArgumentNullException.ThrowIfNull(offer);
        CartResponse? sold = await cart.ChangeAsync((cartId, answers) => cart.Screen.Client.CustomerCard.SellCardAsync(
            new CustomerCardSaleRequest { CartId = cartId, ProductId = offer.ProductId, TierId = tierId, Answers = { answers } }).ResponseAsync, create: true).ConfigureAwait(true);
        return sold is { Cancelled: false };
    }
}

/// <summary>Why a store card cannot be sold, told on screen before the amount is chosen.</summary>
public enum CardSaleProblem
{
    None,

    /// <summary>The card is not offered at this post (<c>ListCardOffers</c> does not list it).</summary>
    NotForSale,

    /// <summary>Offered, but the role of the shift's employee does not allow selling it (no tier).</summary>
    NotAllowed,

    /// <summary>Named card: the sale must have a customer (otherwise <c>card_member_required</c>).</summary>
    NeedsCustomer,
}
