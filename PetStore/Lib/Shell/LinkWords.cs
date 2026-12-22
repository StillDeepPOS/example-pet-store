using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>A counter's link in words, the same on every screen: a cut not yet certain is told, and offline is not a normal state.</summary>
public static class LinkWords
{
    public static string Desk(HostLinkState link, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(lang);
        return link switch
        {
            HostLinkState.Online => lang.L("En ligne", "Online"),
            HostLinkState.Uncertain => lang.L("Liaison incertaine", "Uncertain link"),
            HostLinkState.Slow => lang.L("Liaison lente", "Slow link"),
            HostLinkState.ServerDatabaseDown => lang.L("Serveur sans sa base", "Server without its database"),
            _ => lang.L("Hors ligne", "Offline"),
        };
    }
}
