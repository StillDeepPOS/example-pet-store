using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Shop window filtered by the scan field's input: when does it come back whole? The number of lines is not enough: the
/// post adds a repeated item onto its last line (the quantity goes up, no extra line).
/// </summary>
internal static class SaleShowcase
{
    /// <summary>The cart's fingerprint: each line and its quantity. An add, merged or not, changes it.</summary>
    internal static string Fingerprint(Cart? cart)
        => cart is null ? string.Empty : string.Join('|', cart.Lines.Select(l => l.LineId + ":" + l.Quantity?.MilliUnits));

    /// <summary>
    /// True when the read put an item in the cart (line named by the post, or cart changed by the dialog that followed): the
    /// field is empty, the shop window comes back whole. False for a search by name that lists several items: the filter stays.
    /// </summary>
    internal static bool Restores(ScanResult read, string before, string after)
        => read.Matches.Count == 0
            && ((read.DesignatesCase == ScanResult.DesignatesOneofCase.Product && read.Product.LineId.Length > 0) || before != after);
}
