using System.Globalization;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Order of the names of lists read once per window. Formatting and reading of typed numbers (amounts, quantities, input
/// errors) follow the post's language: <see cref="Lang"/>.
/// </summary>
public static class ListOrder
{
    /// <summary>Alphabetical order of the reference lists (species, breeds): the database's, in French.</summary>
    public static StringComparer Names { get; } = StringComparer.Create(CultureInfo.GetCultureInfo("fr-CA"), CompareOptions.IgnoreCase);
}
