using System.Text.RegularExpressions;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>Item name on screen: a number and its unit stay on the same line (« 500 g », « 125 gal », « 10 % »).</summary>
public static partial class ItemText
{
    public static string Name(string? name) => string.IsNullOrEmpty(name) ? string.Empty : UnitGap().Replace(name, "\u00A0");

    [GeneratedRegex(@"(?<=\d) +(?=(?:mg|kg|g|ml|cl|l|L|lb|lbs|oz|gal|mm|cm|m|po|pi|W|V|h|min|%)(?![\p{L}\d]))")]
    private static partial Regex UnitGap();
}
