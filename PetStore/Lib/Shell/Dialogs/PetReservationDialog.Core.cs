using System.Globalization;
using System.Text.Json.Nodes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Every call the pet reservation dialog (<see cref="PetReservationDialog"/>) makes to the Pets extension, through the POS
/// core. No display code here: how long a pet may be held is the extension's rule (<c>pets.sale_reserve_terms</c>).
/// </summary>
public sealed class PetReservationCore(PostScreen screen)
{
    /// <summary>The extension's terms for holding this pet (default and longest end date).</summary>
    public async Task<PetReservationTerms> TermsAsync(PetView pet)
    {
        ExtensionCallResponse read = await screen.Client.Extension.CallExtensionAsync(new ExtensionCallRequest
        {
            Operation = "pets.sale_reserve_terms",
            InputJson = new JsonObject { ["animalId"] = pet.Id }.ToJsonString(),
        });
        return PetReservationTerms.FromJson(JsonNode.Parse(read.PayloadJson)!.AsObject());
    }

    /// <summary>Holds the pet for the customer until the chosen day, at the price of its sheet.</summary>
    public async Task ReserveAsync(PetView pet, Guid reservationId, Guid memberId, DateOnly until)
        => await screen.Client.Extension.CallExtensionAsync(new ExtensionCallRequest
        {
            Operation = "pets.sale_reserve",
            InputJson = new JsonObject
            {
                ["animalId"] = pet.Id,
                ["reservationId"] = reservationId,
                ["memberId"] = memberId,
                ["priceCents"] = pet.SalePriceCents,
                ["until"] = until.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            }.ToJsonString(),
        });
}
