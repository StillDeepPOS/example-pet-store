using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Length of a fixed-duration rental (<c>Product.rental_validity</c>, mode « duration »), in minutes, to prefill the expected
/// return and show it. The engine computes the real due date; 0 = no fixed duration that can be expressed here.
/// </summary>
public static class RentalLength
{
    public static int Minutes(Product product)
    {
        if (product.RentalValidity is not { Mode: "duration", Amount: > 0 } validity) return 0;
        return validity.Unit switch
        {
            "hour" => validity.Amount * 60,
            "day" => validity.Amount * 1440,
            "week" => validity.Amount * 10080,
            _ => 0,
        };
    }
}
