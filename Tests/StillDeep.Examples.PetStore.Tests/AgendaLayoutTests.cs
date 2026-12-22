// no-double exception (file): sizes on screen (Avalonia double API), no amount.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// The agenda laid out for real (Avalonia without a window system, the register's own fonts), at the widths a counter has:
/// the smallest the window accepts, 1024 px, and a full HD screen. No title cut letter by letter, no text over the next day.
/// </summary>
// One Avalonia application per process at a time: the tests that draw screens run one after the other.
[Collection("Avalonia")]
public sealed class AgendaLayoutTests
{
    /// <summary>Margins of the current screen in <see cref="MainShell"/>.</summary>
    private const double ShellMargins = 48;

    [Theory]
    [InlineData(1000, ServiceFamily.Grooming, false)]
    [InlineData(1000, ServiceFamily.Walks, false)]
    [InlineData(1000, ServiceFamily.Grooming, true)]
    [InlineData(1024, ServiceFamily.Grooming, false)]
    [InlineData(1024, ServiceFamily.Walks, true)]
    [InlineData(1280, ServiceFamily.Grooming, false)]
    [InlineData(1920, ServiceFamily.Grooming, false)]
    public async Task The_week_fits_the_screenAsync(int width, ServiceFamily family, bool english)
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(Headless));
        List<string> faults = await session.Dispatch(async () =>
        {
            Lang lang = english ? Lang.English : Lang.French;
            await using PostScreen screen = await PostScreen.OpenAsync(Salon(), new PostScreenOptions { PostLabel = "Caisse boutique", Culture = lang.Culture });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            using AgendaView agenda = new(new PosContext(lang, screen, cart), family, _ => Task.CompletedTask);
            Window window = new() { Width = width - ShellMargins, Height = 520, Content = agenda };
            window.Show();
            await agenda.ShownAsync();
            window.UpdateLayout();
            // To look at a screen without a server or a display: SCREENSHOTS=<folder> dotnet test --filter AgendaLayout
            if (Environment.GetEnvironmentVariable("SCREENSHOTS") is { Length: > 0 } folder)
            {
                window.CaptureRenderedFrame()?.Save(Path.Combine(folder, $"agenda-{width}-{family}-{(english ? "en" : "fr")}.png"));
            }
            List<string> found = Faults(agenda);
            agenda.Hidden();
            window.Close();
            return found;
        }, CancellationToken.None);

        Assert.Empty(faults);
    }

    /// <summary>Texts of the header and of the days' heads cut inside a word, or past the edge of their column.</summary>
    private static List<string> Faults(AgendaView agenda)
    {
        List<string> faults = [];
        List<TextBlock> texts = [.. agenda.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text))];
        Assert.Contains(texts, t => t.DataContext is AgendaDay);
        foreach (TextBlock text in texts)
        {
            foreach (TextLine line in text.TextLayout.TextLines.SkipLast(1))
            {
                int end = line.FirstTextSourceIndex + line.Length;
                if (!char.IsWhiteSpace(text.Text![end - 1]) && text.Text[end - 1] != '-') faults.Add($"cut inside a word: {text.Text}");
            }
            Visual column = text.GetVisualAncestors().OfType<Border>().FirstOrDefault(b => b.Classes.Contains("day")) ?? (Visual)agenda;
            double right = text.TranslatePoint(new Point(text.Bounds.Width, 0), column)!.Value.X;
            if (right > column.Bounds.Width) faults.Add($"past the edge: {text.Text}");
        }
        return faults;
    }

    /// <summary>A loaded week: four to eight appointments a day, as on the demo server.</summary>
    private static PostScreenTests.FakeLink Salon()
    {
        DateTime today = DateTime.UtcNow.Date;
        DateTime sunday = today.AddDays(-(int)today.DayOfWeek);
        ListAppointmentsResponse week = new();
        for (int i = 0; i < 40; i++)
        {
            DateTime start = sunday.AddDays(1 + (i % 6)).AddHours(9 + (i / 6));
            week.Items.Add(new Appointment
            {
                AppointmentId = new Guid(i + 1, 0, 0, new byte[8]).ToString(),
                ServiceProductId = i % 2 == 0 ? "1" : "2",
                ServiceName = i % 2 == 0 ? "Toilettage complet" : "Promenade de groupe",
                CustomerName = "Marie-Christine Tremblay",
                SubjectLabel = "Biscuit",
                AssignedUserName = i % 4 < 2 ? "Josée Toilettage" : "Léa Toilettage",
                StartsAt = Timestamp.FromDateTime(start),
                EndsAt = Timestamp.FromDateTime(start.AddMinutes(90)),
                Status = AppointmentStatus.Booked,
            });
        }
        return PostScreenTests.Post()
            .Reply<SessionToUtcRequest, SessionToUtcResponse>(_ => throw PostScreenTests.Refused(AgendaDays.ZonesUnknown))
            .Reply<ListAppointmentsRequest, ListAppointmentsResponse>(_ => week)
            .Reply<SearchProductsRequest, SearchProductsResponse>(_ => new SearchProductsResponse
            {
                Items =
                {
                    new Product { ProductId = "1", CategoryName = "Toilettage" },
                    new Product { ProductId = "2", CategoryName = "Promenade" },
                },
            });
    }

    /// <summary>The register's application drawn in memory, with its real fonts: a simulated font would hide a word too long.</summary>
    public static class Headless
    {
        public static AppBuilder BuildAvaloniaApp()
            => PetStoreApp.Configure(Lang.French, PostDesign.Register).UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
