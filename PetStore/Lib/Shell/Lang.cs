using System.Globalization;
using StillDeep.Intelligence.Client;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// The post's display language, French or English (the same as the web back office's <c>Lang</c>): texts, number input,
/// amounts and dates are formatted with it; the post's times and the refusals come from the contract
/// (<c>Screen.Format</c>, <c>Screen.Explain</c>).
/// </summary>
public sealed class Lang
{
    public static readonly Lang French = new(CultureInfo.GetCultureInfo("fr-CA"));

    public static readonly Lang English = new(CultureInfo.GetCultureInfo("en-CA"));

    /// <summary>Reading typed numbers in the language's culture, the one of the contract's screens.</summary>
    private readonly ScreenFormat _typed;

    private Lang(CultureInfo culture)
    {
        Culture = culture;
        Names = StringComparer.Create(culture, ignoreCase: true);
        _typed = new ScreenFormat { Culture = culture };
    }


    public CultureInfo Culture { get; }

    public bool IsEnglish => Culture.TwoLetterISOLanguageName == "en";

    /// <summary>
    /// The post's language: « --lang en » or « --lang fr » on the command line, otherwise the system's (English if it is not
    /// French).
    /// </summary>
    public static Lang Of(IReadOnlyList<string> args, CultureInfo system)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(system);
        int asked = args.ToList().IndexOf("--lang");
        string wanted = asked >= 0 && asked + 1 < args.Count ? args[asked + 1] : system.TwoLetterISOLanguageName;
        return wanted.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? English : French;
    }

    /// <summary>The text in the display language.</summary>
    public string L(string fr, string en) => IsEnglish ? en : fr;

    /// <summary>Sorting of the displayed lists in the screen's language (case ignored).</summary>
    public StringComparer Names { get; }

    /// <summary>A day, in minutes: a duration of whole days (a one-week rental) is told in days.</summary>
    private const int MinutesPerDay = 24 * 60;

    /// <summary>A service's duration: « 45 min » under one hour; « 1 h 30 » in French, « 1h 30m » in English; « 7 jours » in whole days.</summary>
    public string Duration(int minutes)
        => minutes >= MinutesPerDay && minutes % MinutesPerDay == 0
            ? (minutes / MinutesPerDay) switch
            {
                1 => L("1 jour", "1 day"),
                int days => string.Create(CultureInfo.InvariantCulture, $"{days} {L("jours", "days")}"),
            }
            : minutes < 60
            ? string.Create(CultureInfo.InvariantCulture, $"{minutes} min")
            : IsEnglish
                ? string.Create(CultureInfo.InvariantCulture, $"{minutes / 60}h {minutes % 60:00}m")
                : string.Create(CultureInfo.InvariantCulture, $"{minutes / 60} h {minutes % 60:00}");

    /// <summary>
    /// Amount or quantity typed at the counter (<see cref="ScreenFormat.TryParseNumber"/>). In French, decimal comma or point.
    /// In English the point is decimal and the comma only groups thousands (« 1,250.00 »): « 12,50 » is refused rather than
    /// read as $12.50 or $1,250. False when the text is not a number, or beyond <see cref="MaxTyped"/> (bound before any
    /// conversion to cents: a huge pasted number would overflow ToCents during rendering).
    /// </summary>
    public bool TryParseAmount(string? text, out decimal value) => _typed.TryParseNumber(text, out value);

    /// <summary>Largest typed number accepted (amount, quantity, weight): a billion, far from what a post sells.</summary>
    public const decimal MaxTyped = ScreenFormat.MaxTyped;

    /// <summary>
    /// Quantity or weight typed: in French like an amount; in English the point is decimal and no comma is accepted, a
    /// quantity « 1,250 » is refused rather than read as one thousand two hundred fifty or one and a quarter.
    /// </summary>
    public bool TryParseQuantity(string? text, out decimal value)
    {
        if (IsEnglish && text is not null && text.Contains(',', StringComparison.Ordinal))
        {
            value = 0m;
            return false;
        }
        return TryParseAmount(text, out value);
    }

    /// <summary>
    /// Name of a payment method as the post returns it (the post's methods, refund plan, payment received): already in the
    /// window's language (header <c>x-display-locale</c>, language set on its session). Its code when it has no name.
    /// </summary>
    public static string PaymentMethod(string code, string? name) => string.IsNullOrWhiteSpace(name) ? code : name;

    public string Cents(long cents) => (cents / 100m).ToString("C", Culture);

    /// <summary>Amount in cents ready to edit in a field: « 12,50 » or « 12.50 » (<see cref="TryParseAmount"/> reads both).</summary>
    public string AmountInput(long cents) => ScreenFormat.ToDecimal(cents).ToString("0.00", Culture);

    public string Count(int value) => value.ToString(Culture);

    /// <summary>Readable quantity: whole for pieces, with the unit for bulk.</summary>
    public string Quantity(decimal quantity, string? saleUnit)
        => string.IsNullOrEmpty(saleUnit)
            ? quantity.ToString("0.##", Culture)
            : quantity.ToString("0.####", Culture) + " " + saleUnit;

    /// <summary>Quantity as it is typed again, at most four decimals.</summary>
    public string QuantityInput(decimal quantity) => quantity.ToString("0.####", Culture);

    /// <summary>Long day of an already local date: « lundi 3 novembre 2026 », « Monday, November 3, 2026 ».</summary>
    public string DateLabel(DateTime date) => date.ToString(IsEnglish ? "dddd, MMMM d, yyyy" : "dddd d MMMM yyyy", Culture);

    /// <summary>Date without the day of the week: « 3 novembre 2026 », « November 3, 2026 ».</summary>
    public string Date(DateTime date) => date.ToString(IsEnglish ? "MMMM d, yyyy" : "d MMMM yyyy", Culture);

    /// <summary>Short day already in the post's time: « lun. 3 nov. », « Mon, Nov 3 ».</summary>
    public string ShortDay(DateTime local) => local.ToString(IsEnglish ? "ddd, MMM d" : "ddd d MMM", Culture);

    /// <summary>Long day already in the post's time, without the year: « lundi 3 novembre », « Monday, November 3 ».</summary>
    public string LongDay(DateTime local) => local.ToString(IsEnglish ? "dddd, MMMM d" : "dddd d MMMM", Culture);

    /// <summary>
    /// The field's number, positive or zero; otherwise the error told by <paramref name="error"/> (DialogChrome's reading, in
    /// the screen's language). <paramref name="optional"/>: a field left empty is 0 (fees, deposit), never a mistyped text.
    /// <paramref name="quantity"/>: a quantity or a weight (<see cref="TryParseQuantity"/>), without a thousands separator.
    /// </summary>
    public bool TryRead(string? text, string what, out decimal value, out string? error, bool optional = false, bool quantity = false)
    {
        error = null;
        if (optional && string.IsNullOrWhiteSpace(text))
        {
            value = 0m;
            return true;
        }
        if ((quantity ? TryParseQuantity(text, out value) : TryParseAmount(text, out value)) && value >= 0) return true;
        if (quantity && IsEnglish && text is not null && text.Contains(',', StringComparison.Ordinal))
        {
            error = $"{what}: \"{text}\" is not a valid quantity: type it without a thousands separator (1250 or 1.5).";
            return false;
        }
        error = string.IsNullOrWhiteSpace(text)
            ? L($"{what} : entrez un nombre.", $"{what}: enter a number.")
            : L($"{what} : « {text} » n'est pas un nombre valide.", $"{what}: \"{text}\" is not a valid number.");
        return false;
    }
}
