using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// The one call behind every photo of the desktop client: catalogue media read from the POS core
/// (<c>CatalogService.GetMedia</c>). Decoding and caching the image is display work, in <see cref="TileArt"/>.
/// </summary>
public static class MediaCore
{
    /// <summary>The bytes of the image at this address; null when the post has none. Throws <c>RpcException</c> when the post does not answer.</summary>
    public static async Task<byte[]?> ReadAsync(IntelligenceClient client, string url)
    {
        ArgumentNullException.ThrowIfNull(client);
        MediaResponse media = await client.Catalog.GetMediaAsync(new GetMediaRequest { Url = url });
        return media.Found && !media.Content.IsEmpty ? media.Content.ToByteArray() : null;
    }
}
