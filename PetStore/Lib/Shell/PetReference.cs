using System.Text.Json.Nodes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Extensions.Abstractions;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Reference record of the Pets extension (species, breed, trait): its id, its label in the window's language, its company
/// label (the one the record keeps) and its values.
/// </summary>
public sealed record PetOption(Guid Id, string Label, string BaseLabel, JsonObject Values);

/// <summary>
/// Reference lists of the Pets extension read through the contract (<c>DocumentService.ListDocuments</c>), once per window,
/// named in the window's language (<see cref="Language"/>, the records' per-language labels), with the store's day
/// (<c>SessionClockService.GetClock</c>, <c>business_day</c>) for the animals' age; the animal's record keeps the ids.
/// </summary>
public sealed record PetReference(
    IReadOnlyList<PetOption> Species,
    IReadOnlyList<PetOption> Breeds,
    IReadOnlyList<PetOption> Traits,
    string Language,
    DateOnly Today)
{
    /// <summary>Records returned per page; a full page asks for another.</summary>
    private const int PageSize = 500;

    /// <summary>The three lists are read together: a record opens at the pace of the slowest.</summary>
    public static async Task<PetReference> LoadAsync(PostScreen screen, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(lang);
        string language = lang.Culture.Name;
        Task<List<Document>> species = ListAsync(screen, new ListDocumentsRequest { TypeCode = PetsExtension.Species });
        Task<List<Document>> breeds = ListAsync(screen, new ListDocumentsRequest { TypeCode = PetsExtension.Breed });
        Task<List<Document>> traits = ListAsync(screen, new ListDocumentsRequest { TypeCode = PetsExtension.Trait });
        Task<SessionClock> clock = screen.Client.SessionClock.GetClockAsync(new SessionClockRequest()).ResponseAsync;
        await Task.WhenAll(species, breeds, traits, clock).ConfigureAwait(true);
        return new(
            Options(await species.ConfigureAwait(true), language),
            Options(await breeds.ConfigureAwait(true), language),
            Options(await traits.ConfigureAwait(true), language),
            language,
            PetNames.TodayOf(await clock.ConfigureAwait(true)));
    }

    /// <summary>Animals the customer owns or shares.</summary>
    public static async Task<List<PetView>> PetsOfAsync(PostScreen screen, Guid memberId, bool includeInactive)
    {
        ArgumentNullException.ThrowIfNull(screen);
        List<Document> pets = await ListAsync(screen, new ListDocumentsRequest
        {
            TypeCode = PetsExtension.Pet,
            MemberId = ContractIds.Text(memberId),
            IncludeInactive = includeInactive,
        }).ConfigureAwait(true);
        return [.. pets.Select(PetView.From)];
    }

    /// <summary>
    /// Items that carry the sale of a specific animal (<c>pets.product</c> record, <c>individual_sale</c>): the engine takes
    /// their price from the animal's record and refuses to add them without it. The shop window therefore never shows them as
    /// tiles; the Adoption tab sells them.
    /// </summary>
    public static async Task<HashSet<string>> IndividualSaleProductsAsync(PostScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        List<Document> products = await ListAsync(screen, new ListDocumentsRequest { TypeCode = PetsExtension.Product }).ConfigureAwait(true);
        return [.. products
            .Where(d => d.ProductId.Length > 0 && !string.IsNullOrWhiteSpace(d.ValuesJson)
                && JsonNode.Parse(d.ValuesJson) is JsonObject values
                && values["individual_sale"] is JsonValue flag && flag.TryGetValue(out bool individual) && individual)
            .Select(d => d.ProductId)];
    }

    /// <summary>All the requested records, page after page; each page goes in its own request.</summary>
    private static async Task<List<Document>> ListAsync(PostScreen screen, ListDocumentsRequest request)
    {
        List<Document> all = [];
        while (true)
        {
            ListDocumentsRequest next = request.Clone();
            next.Limit = PageSize;
            next.Offset = all.Count;
            ListDocumentsResponse page = await screen.Client.Document.ListDocumentsAsync(next).ConfigureAwait(true);
            all.AddRange(page.Documents);
            if (page.Documents.Count < PageSize) return all;
        }
    }

    private static List<PetOption> Options(List<Document> documents, string language)
        => [.. documents
            .Where(d => ContractIds.TryGuid(d.DocumentId, out _))
            .Select(d => new PetOption(ContractIds.ToGuid(d.DocumentId), LabelOf(d, language), d.Label,
                string.IsNullOrWhiteSpace(d.ValuesJson) ? [] : JsonNode.Parse(d.ValuesJson) as JsonObject ?? []))
            .OrderBy(o => o.Label, ListOrder.Names)];

    /// <summary>A record's label in the window's language; without a label in that language, the company's.</summary>
    internal static string LabelOf(Document document, string language) => DocumentLabels.In(document.Labels, language) ?? document.Label;

    /// <summary>Label of a species, breed or trait in the window's language.</summary>
    public string Label(PetOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        return option.Label;
    }

    public string LabelOf(Guid? id)
        => id is null ? string.Empty
            : Species.Concat(Breeds).Concat(Traits).FirstOrDefault(d => d.Id == id) is { } found ? Label(found) : string.Empty;

    public IEnumerable<PetOption> BreedsOf(Guid? species)
        => Breeds.Where(b => species is not null && SpeciesId(b.Values["species"]) == species);

    /// <summary>A trait without a species applies to all.</summary>
    public IEnumerable<PetOption> TraitsOf(Guid? species)
        => Traits.Where(t => t.Values["species"] is not JsonArray list || list.Count == 0
            || (species is not null && list.Any(s => SpeciesId(s) == species)));

    private static Guid? SpeciesId(JsonNode? node)
        => node is JsonValue value && value.TryGetValue(out string? text) && ContractIds.TryGuid(text, out Guid id) ? id : null;

    public bool IsAlert(Guid trait)
        => Traits.FirstOrDefault(t => t.Id == trait)?.Values["alert"] is JsonValue v && v.TryGetValue(out bool alert) && alert;

    /// <summary>« Chien · Labrador · 3 ans », the age in the screen's language (species and breeds come from their records).</summary>
    public string Describe(PetView pet, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(pet);
        ArgumentNullException.ThrowIfNull(lang);
        string? age = pet.Age(Today, lang.Culture.Name);
        return string.Join(" · ", new[] { LabelOf(pet.SpeciesId), LabelOf(pet.BreedId), age }
            .Where(s => !string.IsNullOrEmpty(s)));
    }
}
