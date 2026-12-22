using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>A dialog whose content arrives after it opens (booking, slots of the day) keeps its footer on the screen.</summary>
[Collection("Avalonia")]
public sealed class PosDialogTests
{
    [Fact]
    public async Task A_dialog_that_grows_stays_on_the_screenAsync()
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(PostDesignTests.Headless));
        (int Before, int After, int Screen) bottom = await session.Dispatch(async () =>
        {
            await using PostScreen screen = await PostScreen.OpenAsync(PostScreenTests.Post(), new PostScreenOptions { PostLabel = "Test" });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            ConfirmDialog dialog = new(new PosContext(Lang.French, screen, cart), "Titre", "Message", "OK");
            dialog.Show();
            // Shown at a default height first, then at its content's.
            await PostScreenTests.Eventually(() => dialog.Bounds.Height < 250);
            int area = dialog.Screens.Primary!.WorkingArea.Bottom;
            // Standing at the bottom of the screen, as a dialog of a small counter does.
            dialog.Position = new PixelPoint(0, area - (int)dialog.Bounds.Height);
            int before = Bottom();
            dialog.FindControl<TextBlock>("Message")!.Text = string.Join('\n', Enumerable.Repeat("Créneau", 12));
            await PostScreenTests.Eventually(() => dialog.Bounds.Height > 250);
            int after = Bottom();
            dialog.Close();
            return (before, after, area);

            int Bottom() => dialog.Position.Y + (int)dialog.Bounds.Height;
        }, CancellationToken.None);

        Assert.Equal(bottom.Screen, bottom.Before);
        Assert.InRange(bottom.After, 1, bottom.Screen);
    }
}
