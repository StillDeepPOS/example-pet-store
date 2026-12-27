using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Discount typed at the counter in a single field: « 10 % » (a simple percentage) or « 5,00 » (an amount). The screen does
/// not compute what it takes off: the engine tells it on the pre-tax base of the cart or the line
/// (<c>SalesService.PreviewDiscount</c>) and applies it by the same rule (<c>ApplyDiscount</c>, source <c>MANUAL_OVERRIDE</c>).
/// </summary>
public sealed record DiscountEntry
{
    /// <summary>
    /// The contract reads a rate in millionths (1 000 000 = 100 %): one percentage point is 10 000. The screen's only unit
    /// conversion, done here and nowhere else.
    /// </summary>
    private const decimal MillionthsPerPercent = 1_000_000m / 100m;

    private DiscountEntry(decimal? percent, long? cents)
    {
        Percent = percent;
        Cents = cents;
    }

    /// <summary>Simple percentage typed or touched (10 for 10 %); null for an amount.</summary>
    public decimal? Percent { get; }

    /// <summary>Typed amount, in cents; null for a percentage.</summary>
    public long? Cents { get; }

    /// <summary>A simple percentage: 10 for 10 %.</summary>
    public static DiscountEntry Percentage(decimal percent) => new(percent, null);

    /// <summary>A typed amount, in cents: 500 for $5.00 (the screen reads the input in its own language).</summary>
    public static DiscountEntry Amount(long cents) => new(null, cents);

    /// <summary>The percentage as the contract reads it: 10 % = 100 000 millionths.</summary>
    public long PercentMillionths => Percent is { } percent ? (long)(percent * MillionthsPerPercent) : 0;

    /// <param name="error">What is wrong, to show in the window; null when the text is a discount.</param>
    public static bool TryParse(string? text, ScreenFormat format, out DiscountEntry? entry, out string? error)
    {
        ArgumentNullException.ThrowIfNull(format);
        entry = null;
        string typed = (text ?? string.Empty).Trim();
        bool percent = typed.Length > 0 && typed[^1] == '%';
        if (!format.TryParseNumber(percent ? typed[..^1] : typed, out decimal value) || value <= 0)
        {
            error = "Entrez un montant (5,00) ou un pourcentage (10 %).";
            return false;
        }
        if (percent && value > 100)
        {
            error = "Le pourcentage ne dépasse pas 100.";
            return false;
        }
        entry = percent ? Percentage(value) : new DiscountEntry(null, ScreenFormat.ToCents(value));
        error = null;
        return true;
    }

    /// <summary>What the discount would take off the cart (<paramref name="lineId"/> empty) or a line, without changing anything.</summary>
    public SalePreviewDiscountRequest Preview(string cartId, string? lineId) => new()
    {
        CartId = cartId,
        LineId = lineId ?? string.Empty,
        PercentMillionths = PercentMillionths,
        FixedAmount = Cents is { } cents ? new Money { Cents = cents } : null,
    };

    /// <summary>The discount applied by the engine on the pre-tax base; <paramref name="reason"/> names it and stays in the audit.</summary>
    public ApplyDiscountRequest Apply(string cartId, string? lineId, string reason) => new()
    {
        CartId = cartId,
        Source = DiscountSource.ManualOverride,
        AppliedToLineId = lineId ?? string.Empty,
        OverrideKind = Percent is null ? DiscountKind.FixedAmount : DiscountKind.Percent,
        OverrideTiming = DiscountTiming.BeforeTaxes,
        OverridePercentBasisPoints = PercentMillionths,
        OverrideFixedAmount = Cents is { } cents ? new Money { Cents = cents } : null,
        OverrideReason = reason,
    };
}
