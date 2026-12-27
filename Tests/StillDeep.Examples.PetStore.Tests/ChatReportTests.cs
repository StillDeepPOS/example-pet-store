// no-double exception (file): sizes on screen (Avalonia double API), no amount.
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// A report shared by a colleague, in the register's chat panel drawn for real: its whole title on a button big enough for a
/// finger, and the server asked where it opens. The simulated link answers with an address that is not a web page, so
/// nothing opens on the machine that runs the tests.
/// </summary>
[Collection("Avalonia")]
public sealed class ChatReportTests
{
    private const string Sent = "http://poste-gerante:50080/reports/view?d=abc";
    private const string Title = "Ventes par jour, comparées aux trente jours d'avant";
    private static readonly Timestamp s_at = Timestamp.FromDateTime(new DateTime(2026, 11, 16, 20, 45, 0, DateTimeKind.Utc));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_shared_report_is_a_button_that_asks_the_server_where_it_opensAsync(bool english)
    {
        PostScreenTests.FakeLink link = Colleague();
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(AgendaLayoutTests.Headless));
        List<string> faults = await session.Dispatch(async () =>
        {
            Lang lang = english ? Lang.English : Lang.French;
            await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique", Culture = lang.Culture });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            await PostScreenTests.Eventually(() => PostChat.IsOnline(screen.Chat.Current));
            using ChatPanel panel = new(new PosContext(lang, screen, cart));
            Window window = new() { Width = 420, Height = 620, Content = panel };
            try
            {
                window.Show();
                panel.Toggle();
                ListBox contacts = panel.FindControl<ListBox>("Contacts")!;
                await UntilAsync(() => contacts.ItemCount > 0);
                contacts.SelectedIndex = 0;
                await UntilAsync(() => Reports(panel).Count == 2);
                window.UpdateLayout();
                // To look at a screen without a server or a display: SCREENSHOTS=<folder> dotnet test --filter ChatReport
                if (Environment.GetEnvironmentVariable("SCREENSHOTS") is { Length: > 0 } folder)
                {
                    window.CaptureRenderedFrame()?.Save(Path.Combine(folder, $"chat-report-{(english ? "en" : "fr")}.png"));
                }

                List<Button> reports = Reports(panel);
                List<string> found = [];
                string[] titles = [Title, english ? "Open the report" : "Ouvrir le rapport"];
                for (int i = 0; i < reports.Count; i++)
                {
                    TextBlock text = reports[i].GetVisualDescendants().OfType<TextBlock>().First();
                    if (text.Text != titles[i]) found.Add($"title: {text.Text}");
                    Border bubble = reports[i].GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("bubble"));
                    if (Equals(Paint(reports[i].Background), Paint(bubble.Background))) found.Add($"same color as its bubble: {text.Text}");
                    if (reports[i].Bounds.Height < 44) found.Add($"height: {reports[i].Bounds.Height}");
                    if (text.TextLayout.TextLines.Any(l => l.HasCollapsed || l.HasOverflowed)) found.Add($"cut: {text.Text}");
                }
                reports[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await UntilAsync(() => link.Calls<ChatOpenReportRequest>() > 0);
                return found;
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

        Assert.Empty(faults);
        Assert.Equal(Sent, Assert.Single(link.Requests.OfType<ChatOpenReportRequest>()).Address);
    }

    private static Color? Paint(IBrush? brush) => (brush as ISolidColorBrush)?.Color;

    private static List<Button> Reports(ChatPanel panel)
        => [.. panel.GetVisualDescendants().OfType<Button>().Where(b => b.DataContext is ReportRow)];

    /// <summary>Lets the screen's own thread work until this is true.</summary>
    private static async Task UntilAsync(Func<bool> ready)
    {
        for (int i = 0; i < 400 && !ready(); i++) await Task.Delay(25);
        Assert.True(ready());
    }

    private static PostScreenTests.FakeLink Colleague() => PostScreenTests.Post()
        .Reply<SessionGetRequest, SessionState>(_ => new SessionState
        {
            Revision = 1,
            User = new UserSummary { UserId = "12", Login = "marie", DisplayName = "Marie" },
            Permissions = { "chat.pos" },
            Shift = new Shift { ShiftId = "019a0000-0000-7000-8000-0000000f0001", Status = ShiftStatus.Open },
        })
        .Reply<ChatGetStateRequest, ChatState>(_ => new ChatState { Presence = new ChatPresence { UserId = "12", DisplayName = "Marie T." } })
        .Reply<ChatListContactsRequest, ChatListContactsResponse>(_ => new ChatListContactsResponse
        {
            Contacts = { new ChatContact { UserId = "40", DisplayName = "Josée Gérante", Initials = "JG", IsOnline = true } },
        })
        .Reply<ChatGetConversationRequest, ChatGetConversationResponse>(_ => new ChatGetConversationResponse
        {
            Messages =
            {
                new ChatMessage { MessageId = "019a0000-0000-7000-8000-0000000f00a1", SenderUserId = "40", CreatedAt = s_at, Body = "Regarde la semaine.", Reports = { new ChatReport { Title = Title, Address = Sent } } },
                new ChatMessage { MessageId = "019a0000-0000-7000-8000-0000000f00a2", SenderUserId = "12", CreatedAt = s_at, Reports = { new ChatReport { Address = Sent } } },
            },
        })
        .Reply<ChatOpenReportRequest, ChatOpenReportResponse>(_ => new ChatOpenReportResponse { Address = "file:///not-a-web-page" });
}
