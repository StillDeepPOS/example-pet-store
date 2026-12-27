using System.Text.Json.Nodes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the adoption gallery (<see cref="AdoptionGallery"/>) makes to the POS core and to the Pets extension. No
/// display code here: the gallery shows what these methods return. A refusal comes back as an <see cref="RpcException"/>
/// unless the method says otherwise.
/// </summary>
public sealed class AdoptionCore(PostScreen screen, SaleCart cart)
{
    /// <summary>
    /// One page of the animals waiting for a family, read through the Pets extension's operation (<c>pets.sale_list</c>);
    /// null when its answer cannot be read. A sheet without a photo in the list gets the one of its record.
    /// </summary>
    public async Task<PetPage?> ReadPageAsync(Guid? after)
    {
        ExtensionCallResponse result = await screen.Client.Extension.CallExtensionAsync(new ExtensionCallRequest
        {
            Operation = "pets.sale_list",
            InputJson = new JsonObject { ["afterId"] = after }.ToJsonString(),
        });
        if (JsonNode.Parse(string.IsNullOrWhiteSpace(result.PayloadJson) ? "{}" : result.PayloadJson) is not JsonObject payload) return null;
        JsonObject[] sheets = [.. (payload["items"] as JsonArray ?? []).OfType<JsonObject>()];
        IReadOnlyDictionary<string, string> photos = await PetPhotos.OfDocumentsAsync(screen, sheets.Select(s => Text(s, "id")));
        List<PetView> pets = [];
        foreach (JsonObject sheet in sheets)
        {
            if (Text(sheet, "photoUrl").Length == 0 && photos.TryGetValue(Text(sheet, "id"), out string? photo)) sheet["photoUrl"] = photo;
            pets.Add(PetView.From(DocumentOf(sheet)));
        }
        return new PetPage(pets, payload["nextId"]?.GetValue<Guid>());
    }

    /// <summary>A customer's display name (the breeder of a pet, for instance); null when it cannot be read.</summary>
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

    /// <summary>
    /// The adopter of an adopted pet: the owner of its record (set by the extension once the sale is paid), then that
    /// customer's name; null when it cannot be read.
    /// </summary>
    public async Task<string?> AdopterNameAsync(PetView pet)
    {
        if (pet.Id is not { } id) return null;
        try
        {
            DocumentResponse read = await screen.Client.Document.GetDocumentAsync(new GetDocumentRequest { DocumentId = ContractIds.Text(id) });
            if (PetView.From(read.Document).OwnerMemberId is not { } owner) return null;
            return await MemberNameAsync(owner);
        }
        catch (RpcException)
        {
            return null;
        }
    }

    /// <summary>Releases a pet held for a customer (Pets extension operation <c>pets.sale_release</c>).</summary>
    public async Task ReleaseAsync(PetView pet)
        => await screen.Client.Extension.CallExtensionAsync(new ExtensionCallRequest
        {
            Operation = "pets.sale_release",
            InputJson = new JsonObject { ["animalId"] = pet.Id, ["cartId"] = pet.ReservationId }.ToJsonString(),
        });

    /// <summary>The sale's customer (the adopter); the cart is created when needed.</summary>
    public Task<CartResponse?> SetAdopterAsync(Guid memberId)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.AssociateMemberAsync(new AssociateMemberRequest
        {
            CartId = cartId,
            MemberId = ContractIds.Text(memberId),
            Answers = { answers },
        }).ResponseAsync, create: true);

    /// <summary>
    /// The pet enters the sale at the price of its sheet, marked <c>pets.sale</c>: the extension makes its quote from it and
    /// refuses a pet held for another customer.
    /// </summary>
    public Task<CartResponse?> AddPetAsync(PetView pet, long productId, long priceCents)
        => cart.ChangeAsync((cartId, answers) => screen.Client.Sales.AddItemAsync(new AddItemRequest
        {
            CartId = cartId,
            ProductId = ContractIds.Text(productId),
            Quantity = SaleUnits.Of(1m),
            UnitPriceOverride = new Money { Cents = priceCents },
            SubjectDocumentId = pet.Id is { } id ? ContractIds.Text(id) : string.Empty,
            SubjectLabel = pet.Name,
            PluginExtensions = new PluginExtensions { Values = { [PetSaleQuote.ExtensionKey] = "true" } },
            Answers = { answers },
        }).ResponseAsync, create: true);

    /// <summary>A pet sheet as the extension returns it in its list, read as a contract document.</summary>
    private static Document DocumentOf(JsonObject sheet) => new()
    {
        DocumentId = Text(sheet, "id"),
        TypeCode = Text(sheet, "typeCode"),
        Label = Text(sheet, "label"),
        ValuesJson = WithPhoto(sheet),
        Status = Text(sheet, "status"),
        OwnerMemberId = Text(sheet, "ownerMemberId"),
    };

    /// <summary>The list carries the photo outside the values (photoUrl); PetPhotos reads it in values.photo_url.</summary>
    private static string WithPhoto(JsonObject sheet)
    {
        JsonObject values = sheet["values"]?.DeepClone() as JsonObject ?? [];
        if (values["photo_url"] is null && Text(sheet, "photoUrl") is { Length: > 0 } photo) values["photo_url"] = photo;
        return values.ToJsonString();
    }

    private static string Text(JsonObject sheet, string name) => sheet[name] is JsonValue value && value.TryGetValue(out string? text) ? text : string.Empty;
}
