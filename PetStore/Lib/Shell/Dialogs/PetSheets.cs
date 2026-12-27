using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Animal records that the sale, adoption and checkout open (<see cref="PetEditDialog"/>, through the contract): they only
/// know the result, as contract or extension types. A refusal from the post is told in a notice; the sale goes on.
/// </summary>
internal static class PetSheets
{
    /// <summary>
    /// Record of a new animal of the customer (null: the owner is chosen first), of the proposed species: the choice to give
    /// back to the question (id and label of the record created), or null.
    /// </summary>
    public static Task<InteractionChoice?> CreateAsync(PosContext context, Guid? customer, Guid? species) => GuardedAsync(context, async () =>
    {
        Guid? ownerId = customer;
        if (ownerId is null)
        {
            if (await CustomerPickerDialog.ShowAsync(context, context.Lang.L("Propriétaire de l'animal", "Pet owner")) is not { } picked) return null;
            ownerId = picked.Id;
        }
        Document? created = await PetEditDialog.ShowAsync(context, new PetView { SpeciesId = species }, ownerId);
        return created is null ? null : new InteractionChoice { Value = created.DocumentId, Label = created.Label };
    });

    /// <summary>Record of an existing animal (<c>DocumentService.GetDocument</c>), opened to view or edit it.</summary>
    public static Task OpenAsync(PosContext context, Guid petId) => GuardedAsync(context, async () =>
    {
        if (await new PetEditCore(context.Screen).PetAsync(petId) is { } full)
        {
            await PetEditDialog.ShowAsync(context, PetView.From(full), ContractIds.TryGuid(full.OwnerMemberId, out Guid member) ? member : null);
        }
        return true;
    });

    /// <summary>Record of a new animal to put up for adoption.</summary>
    public static Task NewForSaleAsync(PosContext context) => GuardedAsync(context, async () =>
    {
        await PetEditDialog.ShowAsync(context, new PetView { SaleState = PetSaleState.ForSale }, null);
        return true;
    });

    private static async Task<T?> GuardedAsync<T>(PosContext context, Func<Task<T?>> work)
    {
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            return await work();
        }
        catch (RpcException ex)
        {
            if (context.Shell is { } shell) await shell.ShowMessageAsync(context.Lang.L("Animal", "Pet"), context.Screen.Explain(ex));
            return default;
        }
    }
}
