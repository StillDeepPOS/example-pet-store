using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>A required extension missing from the post or its server; <see cref="None"/>: nothing is missing, or the server could not tell.</summary>
public enum MissingExtension
{
    None,

    /// <summary>Cash rounding (cash_rounding) is not loaded: cash would be paid to the cent.</summary>
    CashRounding,

    /// <summary>Pets (pets) is not loaded on the post.</summary>
    PetsOnPost,

    /// <summary>The server reached knows no pet type: its Pets extension is missing.</summary>
    PetsOnServer,

    /// <summary>The post lacks an extension and the server, which sends it at connection, was not reached.</summary>
    NotReceived,
}

/// <summary>
/// Extensions the pet store requires before opening a post (Pets, cash rounding), read through the contract: those loaded on
/// the post (<c>HostLocalSettings.extensions</c>, read again at every check), then the server's pet types
/// (<c>DocumentService.ListDocuments</c>) when it answers. The host tells what is missing in its language and refuses the post.
/// </summary>
public static class RequiredExtensions
{

    /// <summary>Code of the cash rounding extension.</summary>
    public const string CashRounding = "cash_rounding";

    /// <summary>Code of the Pets extension.</summary>
    public const string Pets = "pets";

    /// <summary>Type of the species records served by the Pets extension's server.</summary>
    public const string Species = "pets.species";

    /// <summary>
    /// Title of the refusal, in French and in English: it names the missing extension, like the text. Pets, on the post or on
    /// the server, keeps the same title. Empty for <see cref="MissingExtension.None"/>.
    /// </summary>
    public static (string French, string English) Title(MissingExtension missing) => missing switch
    {
        MissingExtension.CashRounding => ("Extension Arrondi du comptant absente", "Cash rounding extension missing"),
        MissingExtension.PetsOnPost or MissingExtension.PetsOnServer => ("Extension Animaux absente", "Pets extension missing"),
        MissingExtension.NotReceived => ("Serveur injoignable", "Server unreachable"),
        _ => (string.Empty, string.Empty),
    };

    /// <summary>What the post itself is missing, in the order the host tells it.</summary>
    public static MissingExtension OnPost(HostLocalSettings local)
    {
        ArgumentNullException.ThrowIfNull(local);
        if (!local.Extensions.Any(e => e.Code == CashRounding)) return MissingExtension.CashRounding;
        return local.Extensions.Any(e => e.Code == Pets) ? MissingExtension.None : MissingExtension.PetsOnPost;
    }

    /// <summary>
    /// What the post is missing, then the server if it answers (<see cref="PostScreen.ServerConnected"/>); with the server
    /// unreachable, only the post is checked, and a lack is <see cref="MissingExtension.NotReceived"/>. Throws <see cref="Grpc.Core.RpcException"/> if a read fails: nothing is refused.
    /// </summary>
    public static Task<MissingExtension> CheckAsync(PostScreen screen, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(screen);
        return CheckAsync(screen, screen.ServerConnected, ct);
    }

    /// <summary>
    /// Like <see cref="CheckAsync(PostScreen, CancellationToken)"/>, with the server said reached by the caller: the announced
    /// return of the link (<see cref="Joined"/>) is trusted, even if the screen's re-read of the link failed. The post's
    /// extensions are read again here: settings not read at opening never pass for a missing extension.
    /// </summary>
    public static async Task<MissingExtension> CheckAsync(PostScreen screen, bool serverJoined, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(screen);
        HostLocalSettings local = await screen.Client.Config.GetLocalSettingsAsync(new HostGetLocalSettingsRequest(), cancellationToken: ct).ConfigureAwait(false);
        MissingExtension onPost = OnPost(local);
        if (onPost != MissingExtension.None) return serverJoined ? onPost : MissingExtension.NotReceived;
        if (!serverJoined) return MissingExtension.None;
        ListDocumentsResponse species = await screen.Client.Document.ListDocumentsAsync(
            new ListDocumentsRequest { TypeCode = Species, Limit = 1 }, cancellationToken: ct).ConfigureAwait(false);
        return species.Documents.Count > 0 ? MissingExtension.None : MissingExtension.PetsOnServer;
    }

    /// <summary>The announced link (<c>register_link_changed</c>) says the server answers: online, uncertain or slow, like <see cref="PostScreen.ServerConnected"/>.</summary>
    public static bool Joined(RegisterLinkChangedEvent changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        return changed.State is ChatRegisterLinkState.Online or ChatRegisterLinkState.Uncertain or ChatRegisterLinkState.Slow;
    }
}
