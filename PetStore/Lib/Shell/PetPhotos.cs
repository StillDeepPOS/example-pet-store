using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// An animal's photo for PetAvatar, one single source for every view: the document's photo (<c>Document.photo_url</c>, set
/// in the Admin, read by <see cref="PetView.PhotoUrl"/>). The record read by <c>GetDocument</c> (cart, agenda, customer
/// file) carries it only there; the old <c>photo_url</c> entry of the values is read second. Only a site address (« /... »)
/// or https is kept.
/// </summary>
public static class PetPhotos
{
    private static readonly ConcurrentDictionary<string, (string? Url, DateTimeOffset Read)> Documents = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(5);

    public static string? Url(PetView pet) => Clean(pet.PhotoUrl is { } photo ? JsonValue.Create(photo) : null) ?? Clean(pet.Original["photo_url"]);

    /// <summary>Photos of the animals targeted by appointments (subject_document_id), read once then kept five minutes.</summary>
    public static async Task<IReadOnlyDictionary<string, string>> OfDocumentsAsync(PostScreen screen, IEnumerable<string> documentIds)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string[] ids = [.. documentIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase)];
        foreach (string id in ids.Where(id => !Documents.TryGetValue(id, out (string? Url, DateTimeOffset Read) known) || now - known.Read > Fresh))
        {
            try
            {
                DocumentResponse read = await screen.Client.Document.GetDocumentAsync(new GetDocumentRequest { DocumentId = id });
                Documents[id] = (read.Document.TypeCode == PetsExtension.Pet ? Url(PetView.From(read.Document)) : null, now);
            }
            catch (RpcException)
            {
                // Unreadable record (deleted, offline): the initial stays, it will be read again later.
                Documents[id] = (null, now);
            }
        }
        return ids.Select(id => (id, Documents.TryGetValue(id, out (string? Url, DateTimeOffset Read) known) ? known.Url : null))
            .Where(x => x.Item2 is not null).ToDictionary(x => x.id, x => x.Item2!, StringComparer.OrdinalIgnoreCase);
    }

    private static string? Clean(JsonNode? node)
        => node is JsonValue value && value.TryGetValue(out string? text) && text.Trim() is { Length: > 0 } url
            && ((url.StartsWith('/', StringComparison.Ordinal) && !url.StartsWith("//", StringComparison.Ordinal)) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            ? url : null;
}