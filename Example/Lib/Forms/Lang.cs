using System.Globalization;

namespace SimplePetStore.Forms;

/// <summary>
/// Language of the screens: French or English (<c>--lang en</c>, otherwise the language of Windows). The texts that come
/// from StillDeep (products, refusals, payment methods) follow the same language.
/// </summary>
public static class Lang
{
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("fr-CA");

    public static bool English => Culture.TwoLetterISOLanguageName == "en";

    /// <summary>Reads <c>--lang fr|en</c>; without it, English when Windows is not in French.</summary>
    public static void Use(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        int at = Array.IndexOf(args, "--lang");
        string wanted = at >= 0 && at + 1 < args.Length ? args[at + 1] : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        Culture = CultureInfo.GetCultureInfo(wanted.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en-CA" : "fr-CA");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = Culture;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = Culture;
    }

    /// <summary>The French text, or the English one.</summary>
    public static string T(string french, string english) => English ? english : french;
}
