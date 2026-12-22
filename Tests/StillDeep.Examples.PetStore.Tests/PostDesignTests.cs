using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// A second post built beside the register (<see cref="PostDesign"/>), as AGENTS.md describes it: its name, its tabs with a
/// screen of its own first, its colours, without changing the Shell.
/// </summary>
// One Avalonia application per process at a time: the tests that draw screens run one after the other.
[Collection("Avalonia")]
public sealed class PostDesignTests
{
    private static readonly PostDesign s_salon = new()
    {
        Title = lang => lang.L("Salon de toilettage", "Grooming salon"),
        Tabs = (post, tabs) =>
        [
            new PosTab("Salon", post.Lang.L("Aujourd'hui au salon", "Today at the salon"), "toilettage", typeof(SalonView), () => new SalonView(post)),
            .. tabs.Where(tab => tab.Key is "Toilettage" or "Clients" or "Vente"),
        ],
        StoreName = "Salon du Lac",
        Logo = new Uri("avares://StillDeep.Examples.PetStore.Shell/Assets/fond-animalerie-jour.webp"),
        Palette = new Uri("avares://StillDeep.Examples.PetStore.Tests/SalonPalette.axaml"),
        Header = new Uri("avares://StillDeep.Examples.PetStore.Tests/SalonHeader.axaml"),
        LogoSaysName = true,
    };

    [Fact]
    public async Task A_salon_opens_on_its_own_screen_with_its_own_tabsAsync()
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(Headless));
        (string? Title, bool StoreWritten, Color PostName, double LogoHeight, string[] Tabs, bool OwnScreen) shown = await session.Dispatch(async () =>
        {
            SessionState signedIn = new()
            {
                User = new UserSummary { UserId = "12", Login = "josee", DisplayName = "Josée" },
                Shift = new Shift { ShiftId = "019a0000-0000-7000-8000-0000000b0001", Status = ShiftStatus.Open },
                Permissions = { "*" },
            };
            await using PostScreen screen = await PostScreen.OpenAsync(
                PostScreenTests.Post().Reply<SessionGetRequest, SessionState>(_ => signedIn), new PostScreenOptions { PostLabel = "Salon", StoreName = s_salon.StoreName, Culture = Lang.French.Culture });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            MainShell shell = new(new PosContext(Lang.French, screen, cart) { Design = s_salon });
            shell.Show();
            Panel views = shell.FindControl<Panel>("TabViews")!;
            await PostScreenTests.Eventually(() => views.Children.Count > 0);
            string[] tabs = [.. shell.FindControl<StackPanel>("TabBar")!.Children.OfType<Button>()
                .Select(tab => ((StackPanel)tab.Content!).Children.OfType<TextBlock>().Single().Text!)];
            bool own = views.Children.Single() is SalonView;
            string? title = shell.Title;
            bool storeWritten = shell.FindControl<TextBlock>("StoreName")!.IsVisible;
            Color postName = ((ISolidColorBrush)shell.FindControl<TextBlock>("PostName")!.Foreground!).Color;
            double logoHeight = shell.GetVisualDescendants().OfType<MedalMark>().First().Bounds.Height;
            if (Environment.GetEnvironmentVariable("SCREENSHOTS") is { Length: > 0 } folder) shell.CaptureRenderedFrame()?.Save(Path.Combine(folder, "salon.png"));
            shell.Close();
            return (title, storeWritten, postName, logoHeight, tabs, own);
        }, CancellationToken.None);

        Assert.Equal("Salon de toilettage", shown.Title);
        // The logo says the store's name; the header has its own colours, and the size the palette gives the logo.
        Assert.False(shown.StoreWritten);
        Assert.Equal(Colors.White, shown.PostName);
        Assert.Equal(48, shown.LogoHeight);
        Assert.Equal(["Aujourd'hui au salon", "Vente", "Clients", "Toilettage"], shown.Tabs);
        Assert.True(shown.OwnScreen);
    }

    /// <summary>A key the salon names takes its colour; the others keep the example's.</summary>
    [Fact]
    public async Task A_palette_lies_over_the_example_oneAsync()
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(Headless));
        (Color Primary, Color Danger) colours = await session.Dispatch(() => (Colour("PrimaryBrush"), Colour("DangerBrush")), CancellationToken.None);

        Assert.Equal(Color.Parse("#FF0A7D8C"), colours.Primary);
        Assert.Equal(Color.Parse("#FFB42318"), colours.Danger);

        static Color Colour(string key)
            => Application.Current!.TryGetResource(key, ThemeVariant.Light, out object? brush) ? ((ISolidColorBrush)brush!).Color : default;
    }

    [SignedInPage]
    private sealed class SalonView(PosContext context) : PosView(context);

    public static class Headless
    {
        public static AppBuilder BuildAvaloniaApp()
            => PetStoreApp.Configure(Lang.French, s_salon).UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
