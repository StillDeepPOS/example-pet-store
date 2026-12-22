using System.Text.Json;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Adoption lines of a sale: a line is one when the Pets extension put its quote on it (<c>CartLine.plugin_data</c>, key
/// <see cref="PetSaleQuote.ExtensionKey"/>). The animal is recognised by its id (<c>snapshot.animalId</c> of the quote,
/// otherwise the line's <c>subject_document_id</c>), never by its name: a grooming for « Rex » is not Rex's adoption.
/// Without the extension, no line is an adoption and the cart stays a plain list.
/// </summary>
public static class CartAdoptions
{
    private static readonly JsonSerializerOptions QuoteJson = new(JsonSerializerDefaults.Web);

    /// <summary>The line carries the Pets extension's quote.</summary>
    public static bool IsAdoption(CartLine line)
        => line.PluginData?.Values.ContainsKey(PetSaleQuote.ExtensionKey) == true;

    /// <summary>The animal's quote (name, species, breed when added); null outside an adoption or for an unreadable quote.</summary>
    public static PetSaleQuote? QuoteOf(CartLine line)
    {
        if (line.PluginData?.Values.TryGetValue(PetSaleQuote.ExtensionKey, out string? json) != true || string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<PetSaleQuote>(json, QuoteJson); }
        catch (JsonException) { return null; }
    }

    /// <summary>Animal adopted by the line: the quote's id, otherwise the line's subject; null outside an adoption.</summary>
    public static Guid? AnimalOf(CartLine line)
    {
        if (!IsAdoption(line)) return null;
        if (QuoteOf(line)?.Snapshot is { AnimalId: var quoted } && quoted != Guid.Empty) return quoted;
        return Guid.TryParse(line.SubjectDocumentId, out Guid subject) ? subject : null;
    }

    /// <summary>A line's name: « Adoption de Moka » for an animal, never a sale or a purchase; otherwise the item (and its animal).</summary>
    public static string LineName(CartLine line, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(lang);
        if (IsAdoption(line))
        {
            string name = line.SubjectLabel.Length > 0 ? line.SubjectLabel : line.DisplayName;
            return lang.L($"Adoption de {name}", $"Adoption of {name}");
        }
        return ItemText.Name(line.SubjectLabel is { Length: > 0 } pet && pet != line.DisplayName ? $"{line.DisplayName} - {pet}" : line.DisplayName);
    }

    /// <summary>
    /// The lines in screen order, with the title of their group: « Adoption » then « Matériel » when the sale has an adoption;
    /// without an adoption, a plain list (null title). The same cart, grouped for the eye only.
    /// </summary>
    public static IEnumerable<(string? Group, CartLine Line)> Grouped(IReadOnlyList<CartLine> lines, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(lang);
        List<CartLine> adoptions = [.. lines.Where(IsAdoption)];
        string? group = adoptions.Count > 0 ? lang.L("ADOPTION", "ADOPTION") : null;
        foreach (CartLine line in adoptions)
        {
            yield return (group, line);
            group = null;
        }
        group = adoptions.Count > 0 ? lang.L("MATÉRIEL", "SUPPLIES") : null;
        foreach (CartLine line in lines.Where(l => !IsAdoption(l)))
        {
            yield return (group, line);
            group = null;
        }
    }

    /// <summary>The sale contains this animal's adoption.</summary>
    public static bool Holds(Cart? cart, Guid animalId)
        => cart is not null && animalId != Guid.Empty && cart.Lines.Any(l => AnimalOf(l) == animalId);
}
