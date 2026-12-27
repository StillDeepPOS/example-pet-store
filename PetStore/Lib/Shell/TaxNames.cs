using System.Collections.Concurrent;
using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Tax names as the configuration gives them (<c>CatalogService.GetActiveTaxes</c>), in the screen's language: the cart
/// only carries each tax's code (<c>Cart.tax_totals</c>), which a screen shows under the name configured in its language.
/// The names read stay for the process, per language; before the first read or without a name, the code is used.
/// </summary>
public static class TaxNames
{
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> ByLanguage = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Reads the names if they are not known yet; a silent server keeps the code. The client sends its own display language
    /// (<see cref="IntelligenceClient.DisplayLocale"/>) and the engine answers in it: the names read are stored under that
    /// language; <paramref name="language"/> only serves a client without a language.
    /// </summary>
    public static async Task LoadAsync(IntelligenceClient client, string language, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        string answered = string.IsNullOrEmpty(client.DisplayLocale) ? language : client.DisplayLocale;
        if (ByLanguage.ContainsKey(answered)) return;
        try
        {
            GetTaxesResponse read = await client.Catalog.GetActiveTaxesAsync(new GetTaxesRequest(),
                new Metadata { { IntelligenceClient.DisplayLocaleHeader, answered } }, cancellationToken: ct);
            ByLanguage[answered] = read.Items
                .Where(t => !string.IsNullOrWhiteSpace(t.DisplayName))
                .GroupBy(t => t.TaxCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().DisplayName, StringComparer.OrdinalIgnoreCase);
        }
        catch (RpcException)
        {
            // Read refused or silent server: the tax code stays displayed, a next opening will read again.
        }
    }

    /// <summary>Name of the tax <paramref name="code"/> in <paramref name="language"/>, or the code if it is not known.</summary>
    public static string Of(string code, string language)
        => ByLanguage.TryGetValue(language, out IReadOnlyDictionary<string, string>? names) && names.TryGetValue(code, out string? name)
            ? name
            : code;
}
