using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>Quantity typed or touched on screen, as the contract reads it: in thousandths (0.482 kg = 482; 3 units = 3000).</summary>
public static class SaleUnits
{
    /// <summary>Thousandths of a unit: the contract's quantity scale (<c>Quantity.milli_units</c>).</summary>
    private const decimal PerUnit = 1000m;

    public static Quantity Of(decimal units) => new() { MilliUnits = (long)Math.Round(units * PerUnit, MidpointRounding.AwayFromZero) };
}
