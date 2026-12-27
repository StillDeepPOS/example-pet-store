using System.Text.Json.Nodes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using RpcException = Grpc.Core.RpcException;
using StatusCode = Grpc.Core.StatusCode;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Every call the pet record dialog (<see cref="PetEditDialog"/>) and its openers (<see cref="PetSheets"/>) make to the POS
/// core. No display code here. A pet is a document of the Pets extension; the extension checks every value it receives.
/// </summary>
public sealed class PetEditCore(PostScreen screen)
{
    /// <summary>One pet record (<c>DocumentService.GetDocument</c>).</summary>
    public async Task<Document?> PetAsync(Guid petId)
        => (await screen.Client.Document.GetDocumentAsync(new GetDocumentRequest { DocumentId = ContractIds.Text(petId) })).Document;

    /// <summary>A customer's display name (the pet's breeder); null when it cannot be read.</summary>
    public async Task<string?> MemberNameAsync(Guid memberId)
    {
        try
        {
            return (await screen.Client.Member.GetMemberByNumberAsync(new GetMemberRequest { MemberId = ContractIds.Text(memberId) })).DisplayName;
        }
        catch (RpcException)
        {
            return null;
        }
    }

    /// <summary>Saves the pet record; a new pet belongs to <paramref name="ownerMemberId"/>.</summary>
    public async Task<Document> SaveAsync(PetView pet, Guid? ownerMemberId)
        => (await screen.Client.Document.SaveDocumentAsync(pet.ToSaveRequest(ownerMemberId))).Document;

    /// <summary>The id of the active product sold under this SKU (the pet's adoption fee); null when there is none.</summary>
    public async Task<long?> ActiveProductIdAsync(string sku)
    {
        try
        {
            Product product = await screen.Client.Catalog.GetProductBySkuAsync(new GetProductRequest { Sku = sku });
            return product.IsActive && ContractIds.TryLong(product.ProductId, out long id) ? id : null;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>Creates a breed record under a species, named as typed (French label).</summary>
    public async Task<Guid> CreateBreedAsync(Guid species, string name)
    {
        DocumentResponse created = await screen.Client.Document.SaveDocumentAsync(new SaveDocumentRequest
        {
            TypeCode = PetsExtension.Breed,
            ValuesJson = new JsonObject { ["name"] = new JsonObject { ["fr"] = name }, ["species"] = ContractIds.Text(species) }.ToJsonString(),
        });
        return ContractIds.ToGuid(created.Document.DocumentId);
    }
}
