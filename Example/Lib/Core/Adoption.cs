using System.Text.Json.Nodes;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace SimplePetStore.Core;

/// <summary>
/// Animals waiting for a family. They belong to the Pets extension, reached through the contract like everything else:
/// its operations (<c>ExtensionService.CallExtension</c>) and its records (<c>DocumentService</c>).
/// <para>
/// An adoption is a normal line of the shared cart, paid with the rest: the animal's sale product, at the fee of its
/// record, with the animal as subject. Pets decides whether an animal can be adopted (<see cref="PetView.AdoptionBlock"/>),
/// requires a customer on the sale, and refuses an animal held by another sale.
/// </para>
/// </summary>
public sealed class Adoption(StillDeepPost post)
{
    private HashSet<string>? _animalProducts;
    private DateOnly _today = DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>All animals for adoption, page after page (Pets operation <c>pets.sale_list</c>).</summary>
    public async Task<IReadOnlyList<PetView>> AnimalsAsync()
    {
        // The store's business day, from the register's clock (the machine's date may differ from the store's).
        SessionClock clock = await post.Client.SessionClock.GetClockAsync(new SessionClockRequest());
        if (DateOnly.TryParseExact(clock.BusinessDay, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out DateOnly today))
        {
            _today = today;
        }
        List<PetView> animals = [];
        Guid? after = null;
        do
        {
            ExtensionCallResponse result = await post.Client.Extension.CallExtensionAsync(new ExtensionCallRequest
            {
                Operation = "pets.sale_list",
                InputJson = new JsonObject { ["afterId"] = after }.ToJsonString(),
            });
            JsonObject page = JsonNode.Parse(string.IsNullOrWhiteSpace(result.PayloadJson) ? "{}" : result.PayloadJson) as JsonObject ?? [];
            foreach (JsonObject item in (page["items"] as JsonArray ?? []).OfType<JsonObject>())
            {
                animals.Add(PetView.From(RecordOf(item)));
            }
            after = page["nextId"]?.GetValue<Guid>();
        }
        while (after is not null);
        return animals;
    }

    /// <summary>
    /// Why an animal cannot be adopted right now, decided by Pets (already adopted, not ready to leave yet, held by another
    /// sale, no fee on its record...); <see cref="PetAdoptionBlock.None"/> when it can. Uses the store's business day read
    /// with the list (<see cref="AnimalsAsync"/>).
    /// </summary>
    public PetAdoptionBlock Block(PetView animal)
    {
        ArgumentNullException.ThrowIfNull(animal);
        return animal.AdoptionBlock(_today, InCart(animal));
    }

    /// <summary>Age of the animal in the screen language (« 3 mois », « 2 years »), worded by Pets.</summary>
    public string AgeText(PetView animal)
    {
        ArgumentNullException.ThrowIfNull(animal);
        return animal.Age(_today, post.Format.Culture.Name) ?? string.Empty;
    }

    /// <summary>The cart line is an adoption (Pets marked it <c>pets.sale</c> when the animal went into the cart).</summary>
    public static bool IsAdoptionLine(CartLine line) => line?.PluginData?.Values.ContainsKey(PetSaleQuote.ExtensionKey) == true;

    /// <summary>The animal is already a line of the sale in progress.</summary>
    public bool InCart(PetView animal)
        => animal?.Id is { } id && post.Sale.Current?.Lines.Any(l => l.SubjectDocumentId == ContractIds.Text(id)) == true;

    /// <summary>
    /// Adds the animal to the sale: its sale product at the fee of its record, the animal as subject, marked for Pets
    /// (<c>pets.sale</c>) so Pets holds it for this sale. The sale must have a customer first (<see cref="Sale.SetCustomerAsync"/>).
    /// </summary>
    public Task AdoptAsync(PetView animal)
    {
        ArgumentNullException.ThrowIfNull(animal);
        return post.Sale.ChangeAsync((cartId, answers) => post.Client.Sales.AddItemAsync(new AddItemRequest
        {
            CartId = cartId,
            ProductId = animal.SaleProductId is { } product ? ContractIds.Text(product) : string.Empty,
            Quantity = new Quantity { MilliUnits = 1000 },
            UnitPriceOverride = animal.SalePriceCents is { } fee ? new Money { Cents = fee } : null,
            SubjectDocumentId = animal.Id is { } id ? ContractIds.Text(id) : string.Empty,
            SubjectLabel = animal.Name,
            PluginExtensions = new PluginExtensions { Values = { [PetSaleQuote.ExtensionKey] = "true" } },
            Answers = { answers },
        }).ResponseAsync, create: true);
    }

    /// <summary>
    /// Products that sell one precise animal (Pets records <c>pets.product</c> with <c>individual_sale</c>): they are sold
    /// from the Adoption tab only, so the catalog does not list them. Read once.
    /// </summary>
    public async Task<HashSet<string>> AnimalProductIdsAsync()
    {
        if (_animalProducts is { } known) return known;
        ListDocumentsResponse records = await post.Client.Document.ListDocumentsAsync(new ListDocumentsRequest { TypeCode = PetsExtension.Product, Limit = 500 });
        _animalProducts = [.. records.Documents
            .Where(d => d.ProductId.Length > 0 && !string.IsNullOrWhiteSpace(d.ValuesJson)
                && JsonNode.Parse(d.ValuesJson)?["individual_sale"] is JsonValue flag && flag.TryGetValue(out bool individual) && individual)
            .Select(d => d.ProductId)];
        return _animalProducts;
    }

    /// <summary>An animal of the <c>pets.sale_list</c> page, read as a contract record so <see cref="PetView.From(Document)"/> reads it.</summary>
    private static Document RecordOf(JsonObject item)
    {
        JsonObject values = item["values"]?.DeepClone() as JsonObject ?? [];
        if (values["photo_url"] is null && Text(item, "photoUrl") is { Length: > 0 } photo) values["photo_url"] = photo;
        return new Document
        {
            DocumentId = Text(item, "id"),
            TypeCode = Text(item, "typeCode"),
            Label = Text(item, "label"),
            ValuesJson = values.ToJsonString(),
            Status = Text(item, "status"),
            OwnerMemberId = Text(item, "ownerMemberId"),
        };
    }

    private static string Text(JsonObject item, string name) => item[name] is JsonValue value && value.TryGetValue(out string? text) ? text : string.Empty;
}
