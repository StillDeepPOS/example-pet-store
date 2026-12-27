using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>The customer chosen for an appointment stays on the booking, with their animal.</summary>
[Collection("Avalonia")]
public sealed class BookingDialogTests
{
    private static readonly Guid Marie = Guid.Parse("019a0000-0000-7000-8000-0000000a0001");
    private static readonly Guid Moka = Guid.Parse("019a0000-0000-7000-8000-0000000d0001");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_chosen_customer_is_booked_with_their_animalAsync(bool typed)
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(PostDesignTests.Headless));
        CreateAppointmentRequest sent = await session.Dispatch(async () =>
        {
            PostScreenTests.FakeLink link = Booking();
            await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Test", Culture = Lang.French.Culture });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            PosContext context = new(Lang.French, screen, cart);
            MainShell shell = new(context);
            shell.Show();
            await PostScreenTests.Eventually(() => screen.State.User is not null);
            Task<DateTime?> booking = BookingDialog.ShowAsync(context, new DateTime(2026, 7, 2),
                customer: typed ? null : new CustomerChoice(Marie, "Marie Roy", "819 555-0100"));
            await PostScreenTests.Eventually(() => shell.OwnedWindows.OfType<BookingDialog>().Any());
            BookingDialog dialog = shell.OwnedWindows.OfType<BookingDialog>().Single();
            if (typed)
            {
                TextBox name = dialog.FindControl<TextBox>("CustomerName")!;
                name.Text = "Mar";
                ListBox matches = dialog.FindControl<ListBox>("Matches")!;
                await PostScreenTests.Eventually(() => matches.IsVisible);
                name.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            }
            ComboBox pet = dialog.FindControl<ComboBox>("Pet")!;
            Panel slots = dialog.FindControl<Panel>("Slots")!;
            await PostScreenTests.Eventually(() => slots.Children.Count > 0 && pet.SelectedItem is not null);
            // Change notices of the text fields are posted: let the pending ones arrive, as they do before a click.
            Dispatcher.UIThread.RunJobs();
            slots.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            dialog.GetVisualDescendants().OfType<Button>()
                .Single(button => button.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == "Réserver"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await PostScreenTests.Eventually(() => link.Calls<CreateAppointmentRequest>() == 1);
            await booking;
            shell.Close();
            return link.Requests.OfType<CreateAppointmentRequest>().Single();
        }, CancellationToken.None);

        Assert.Equal(ContractIds.Text(Marie), sent.MemberId);
        Assert.Equal(ContractIds.Text(Moka), sent.SubjectDocumentId);
        Assert.Equal("Marie Roy", sent.CustomerName);
    }

    private static PostScreenTests.FakeLink Booking()
    {
        Timestamp nine = Timestamp.FromDateTime(new DateTime(2026, 7, 2, 13, 0, 0, DateTimeKind.Utc));
        SessionState signedIn = new()
        {
            User = new UserSummary { UserId = "12", Login = "marie", DisplayName = "Marie" },
            Shift = new Shift { ShiftId = "019a0000-0000-7000-8000-0000000b0001", Status = ShiftStatus.Open },
            Permissions = { "*" },
        };
        return PostScreenTests.Post()
            .Reply<SessionGetRequest, SessionState>(_ => signedIn)
            .Reply<SearchProductsRequest, SearchProductsResponse>(_ => new SearchProductsResponse
            {
                Items = { new Product { ProductId = "019a0000-0000-7000-8000-0000000e0001", DisplayName = "Tonte" } },
            })
            .Reply<SessionToUtcRequest, SessionToUtcResponse>(request => new SessionToUtcResponse { Instants = { nine, nine } })
            .Reply<GetAvailabilityRequest, GetAvailabilityResponse>(_ => new GetAvailabilityResponse
            {
                Slots = { new AvailableSlot { UserId = "12", UserName = "Marie", StartsAt = nine } },
            })
            .Reply<SearchMembersRequest, SearchMembersResponse>(_ => new SearchMembersResponse
            {
                Items = { new Member { MemberId = ContractIds.Text(Marie), DisplayName = "Marie Roy", Phone = "819 555-0100" } },
            })
            .Reply<SessionClockRequest, SessionClock>(_ => new SessionClock())
            .Reply<ListDocumentsRequest, ListDocumentsResponse>(request => request.TypeCode == PetsExtension.Pet
                ? new ListDocumentsResponse { Documents = { new Document { DocumentId = ContractIds.Text(Moka), Label = "Moka", ValuesJson = """{"name":"Moka"}""" } } }
                : new ListDocumentsResponse())
            .Reply<CreateAppointmentRequest, AppointmentResponse>(_ => new AppointmentResponse());
    }
}
