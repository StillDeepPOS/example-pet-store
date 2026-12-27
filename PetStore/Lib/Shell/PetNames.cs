using System.Globalization;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Extensions.Abstractions;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Species and breeds of the Pets extension read through the contract (<c>DocumentService.ListDocuments</c>), named in the
/// window's language (the records' per-language labels), with the store's day (<c>SessionClockService.GetClock</c>,
/// <c>business_day</c>): enough to describe an animal in a list (« Chien · Labrador · 3 ans »). Read once per screen.
/// </summary>
public sealed class PetNames
{
    private readonly Dictionary<string, string> _labels;
    private readonly Lang _lang;

    private PetNames(Dictionary<string, string> labels, DateOnly today, Lang lang)
    {
        _labels = labels;
        Today = today;
        _lang = lang;
    }

    /// <summary>The store's day; the UTC day while the post does not know its time zone.</summary>
    public DateOnly Today { get; }

    public static async Task<PetNames> LoadAsync(PostScreen screen, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(lang);
        Task<ListDocumentsResponse> species = screen.Client.Document.ListDocumentsAsync(new ListDocumentsRequest { TypeCode = PetsExtension.Species }).ResponseAsync;
        Task<ListDocumentsResponse> breeds = screen.Client.Document.ListDocumentsAsync(new ListDocumentsRequest { TypeCode = PetsExtension.Breed }).ResponseAsync;
        Task<SessionClock> clock = screen.Client.SessionClock.GetClockAsync(new SessionClockRequest()).ResponseAsync;
        await Task.WhenAll(species, breeds, clock).ConfigureAwait(true);
        Dictionary<string, string> labels = new(StringComparer.OrdinalIgnoreCase);
        foreach (Document document in (await species.ConfigureAwait(true)).Documents.Concat((await breeds.ConfigureAwait(true)).Documents))
        {
            labels[document.DocumentId] = DocumentLabels.In(document.Labels, lang.Culture.Name) ?? document.Label;
        }
        return new PetNames(labels, TodayOf(await clock.ConfigureAwait(true)), lang);
    }

    /// <summary>The store's day as told by the post; without a known time zone, the UTC day of its time.</summary>
    public static DateOnly TodayOf(SessionClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return DateOnly.TryParseExact(clock.BusinessDay, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day)
            ? day
            : DateOnly.FromDateTime(clock.UtcNow?.ToDateTime() ?? DateTime.UnixEpoch);
    }

    public string LabelOf(Guid? id)
        => id is { } known && _labels.TryGetValue(ContractIds.Text(known), out string? label) ? label : string.Empty;

    /// <summary>« Chien · Labrador · 3 ans », the age in the window's language (species and breeds come from their records).</summary>
    public string Describe(PetView pet)
    {
        ArgumentNullException.ThrowIfNull(pet);
        return string.Join(" · ", new[] { LabelOf(pet.SpeciesId), LabelOf(pet.BreedId), pet.Age(Today, _lang.Culture.Name) }.Where(s => !string.IsNullOrEmpty(s)));
    }
}
