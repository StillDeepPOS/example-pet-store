using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// The calls the desktop host (<see cref="PetStoreApp"/>) makes to the POS core once the post is up, before the window
/// opens. No display code here.
/// </summary>
public static class StartupCore
{
    /// <summary>Items, categories and payment methods come back in the post's language.</summary>
    public static async Task SetScreenLanguageAsync(PostScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        await screen.Client.Session.SetScreenLanguageAsync(new SessionLanguageRequest { Language = screen.Format.Culture.Name });
    }

    /// <summary>Is the post's printer the demo one (<c>shows_previews</c>), whose prints the screen shows instead of paper?</summary>
    public static async Task<bool> ShowsPrintPreviewsAsync(PostScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        return (await screen.Client.Printing.GetPrintSettingsAsync(new PrintingSettingsRequest())).ShowsPreviews;
    }
}
