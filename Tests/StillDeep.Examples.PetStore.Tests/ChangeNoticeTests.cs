using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// A text box and a calendar tell of a change after the code that wrote it has moved on: what the screen writes itself must
/// not pass for a gesture of the employee.
/// </summary>
[Collection("Avalonia")]
public sealed class ChangeNoticeTests
{
    private static readonly SessionState SignedIn = new()
    {
        User = new UserSummary { UserId = "12", Login = "marie", DisplayName = "Marie" },
        Shift = new Shift { ShiftId = "019a0000-0000-7000-8000-0000000b0001", Status = ShiftStatus.Open },
        Permissions = { "*" },
    };

    [Fact]
    public async Task The_next_free_day_stays_announcedAsync()
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(PostDesignTests.Headless));
        string? hint = await session.Dispatch(async () =>
        {
            Timestamp Day(int day) => Timestamp.FromDateTime(new DateTime(2026, 7, day, 12, 0, 0, DateTimeKind.Utc));
            int asked = 0;
            PostScreenTests.FakeLink link = PostScreenTests.Post()
                .Reply<SessionGetRequest, SessionState>(_ => SignedIn)
                .Reply<SearchProductsRequest, SearchProductsResponse>(_ => new SearchProductsResponse
                {
                    Items = { new Product { ProductId = "019a0000-0000-7000-8000-0000000e0001", DisplayName = "Tonte" } },
                })
                .Reply<SessionToUtcRequest, SessionToUtcResponse>(request => new SessionToUtcResponse { Instants = { Day(2), Day(3) } })
                // The day asked is full; the week after has a time, and so does that day once it is chosen.
                .Reply<GetAvailabilityRequest, GetAvailabilityResponse>(_ => ++asked == 1
                    ? new GetAvailabilityResponse()
                    : new GetAvailabilityResponse { Slots = { new AvailableSlot { UserId = "12", UserName = "Marie", StartsAt = Day(3) } } });
            await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Test", Culture = Lang.French.Culture });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            PosContext context = new(Lang.French, screen, cart);
            MainShell shell = new(context);
            shell.Show();
            await PostScreenTests.Eventually(() => screen.State.User is not null);
            Task<DateTime?> booking = BookingDialog.ShowAsync(context, new DateTime(2026, 7, 2));
            await PostScreenTests.Eventually(() => shell.OwnedWindows.OfType<BookingDialog>().Any());
            BookingDialog dialog = shell.OwnedWindows.OfType<BookingDialog>().Single();
            await PostScreenTests.Eventually(() => dialog.FindControl<Panel>("Slots")!.Children.Count > 0);
            await Task.Delay(200);
            TextBlock shown = dialog.FindControl<TextBlock>("SlotsHint")!;
            string? text = shown.IsVisible ? shown.Text : null;
            dialog.Close();
            shell.Close();
            return text;
        }, CancellationToken.None);

        Assert.Contains("prochain jour libre", hint);
    }

    [Fact]
    public async Task A_day_cleared_then_picked_again_shows_its_slotsAsync()
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(PostDesignTests.Headless));
        int shown = await session.Dispatch(async () =>
        {
            Timestamp nine = Timestamp.FromDateTime(new DateTime(2026, 7, 2, 13, 0, 0, DateTimeKind.Utc));
            PostScreenTests.FakeLink link = PostScreenTests.Post()
                .Reply<SessionGetRequest, SessionState>(_ => SignedIn)
                .Reply<SearchProductsRequest, SearchProductsResponse>(_ => new SearchProductsResponse
                {
                    Items = { new Product { ProductId = "019a0000-0000-7000-8000-0000000e0001", DisplayName = "Tonte" } },
                })
                .Reply<SessionToUtcRequest, SessionToUtcResponse>(_ => new SessionToUtcResponse { Instants = { nine, nine } })
                .Reply<GetAvailabilityRequest, GetAvailabilityResponse>(_ => new GetAvailabilityResponse
                {
                    Slots = { new AvailableSlot { UserId = "12", UserName = "Marie", StartsAt = nine } },
                });
            await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Test", Culture = Lang.French.Culture });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            PosContext context = new(Lang.French, screen, cart);
            MainShell shell = new(context);
            shell.Show();
            await PostScreenTests.Eventually(() => screen.State.User is not null);
            Task<DateTime?> booking = BookingDialog.ShowAsync(context, new DateTime(2026, 7, 2));
            await PostScreenTests.Eventually(() => shell.OwnedWindows.OfType<BookingDialog>().Any());
            BookingDialog dialog = shell.OwnedWindows.OfType<BookingDialog>().Single();
            Panel slots = dialog.FindControl<Panel>("Slots")!;
            await PostScreenTests.Eventually(() => slots.Children.Count > 0);
            CalendarDatePicker day = dialog.FindControl<CalendarDatePicker>("Day")!;
            day.SelectedDate = null;
            await PostScreenTests.Eventually(() => slots.Children.Count == 0);
            day.SelectedDate = new DateTime(2026, 7, 2);
            await PostScreenTests.Eventually(() => slots.Children.Count > 0);
            int count = slots.Children.Count;
            dialog.Close();
            shell.Close();
            return count;
        }, CancellationToken.None);

        Assert.Equal(1, shown);
    }

    [Fact]
    public async Task A_name_searched_with_Enter_keeps_its_resultsAsync()
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(PostDesignTests.Headless));
        string[] after = await session.Dispatch(async () =>
        {
            Product collar = new() { ProductId = "019a0000-0000-7000-8000-0000000e0002", DisplayName = "Collier", ProductKind = "goods" };
            PostScreenTests.FakeLink link = PostScreenTests.Post()
                .Reply<SessionGetRequest, SessionState>(_ => SignedIn)
                .Reply<SearchProductsRequest, SearchProductsResponse>(_ => new SearchProductsResponse())
                .Reply<ScanSubmitRequest, ScanResult>(_ => new ScanResult { Code = "col", Matches = { collar } });
            await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Test", Culture = Lang.French.Culture });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            MainShell shell = new(new PosContext(Lang.French, screen, cart));
            shell.Show();
            Panel views = shell.FindControl<Panel>("TabViews")!;
            await PostScreenTests.Eventually(() => views.Children.OfType<SaleView>().Any());
            SaleView sale = views.Children.OfType<SaleView>().Single();
            TextBox box = sale.FindControl<TextBox>("ScanBox")!;
            box.Text = "col";
            await Task.Delay(600);
            int searches = link.Calls<SearchProductsRequest>();
            box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            await PostScreenTests.Eventually(() => link.Calls<ScanSubmitRequest>() == 1);
            // Past the pause after which a typed name filters the items.
            await Task.Delay(600);
            string[] later = [.. link.Requests.OfType<SearchProductsRequest>().Skip(searches).Select(request => request.Query)];
            shell.Close();
            return later;
        }, CancellationToken.None);

        Assert.Empty(after);
    }
}
