using System.Globalization;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Customer record of the posts on the contract, over a simulated link like <see cref="PostScreenTests"/>: animal reference
/// lists in the window's language and the store's day, a reservation's state in plain words, an appointment's status, a file's content and type.
/// No engine runs; the screens themselves are checked by running the posts.
/// </summary>
public sealed class CustomerHistoryTests
{
    private const string Dog = "019a0000-0000-7000-8000-0000000d0001";
    private const string Labrador = "019a0000-0000-7000-8000-0000000d0002";
    private const string Calm = "019a0000-0000-7000-8000-0000000d0003";
    private const string Bites = "019a0000-0000-7000-8000-0000000d0004";
    private const string Marie = "019a0000-0000-7000-8000-0000000f0001";

    private static PostScreenTests.FakeLink Pets(int extraBreeds = 0)
        => PostScreenTests.Post()
            .Reply<SessionClockRequest, SessionClock>(_ => new SessionClock
            {
                ZonesKnown = true,
                ServerZone = "America/Toronto",
                PostZone = "America/Toronto",
                BusinessDay = "2026-11-13",
                UtcNow = Timestamp.FromDateTime(new DateTime(2026, 11, 14, 3, 30, 0, DateTimeKind.Utc)),
            })
            .Reply<ListDocumentsRequest, ListDocumentsResponse>(request => Documents(request, extraBreeds));

    /// <summary>Reference records returned by type; breeds are read in pages of 500.</summary>
    private static ListDocumentsResponse Documents(ListDocumentsRequest request, int extraBreeds)
    {
        ListDocumentsResponse response = new();
        if (request.TypeCode == PetsExtension.Species)
        {
            response.Documents.Add(new Document { DocumentId = Dog, Label = "Chien", Labels = { ["fr"] = "Chien", ["en"] = "Dog" } });
        }
        else if (request.TypeCode == PetsExtension.Breed)
        {
            List<Document> all = [new Document { DocumentId = Labrador, Label = "Labrador", ValuesJson = $$"""{"species":"{{Dog}}"}""" }];
            for (int i = 0; i < extraBreeds; i++)
            {
                all.Add(new Document
                {
                    DocumentId = string.Create(CultureInfo.InvariantCulture, $"019a0000-0000-7000-8000-0000001{i:00000}"),
                    Label = string.Create(CultureInfo.InvariantCulture, $"Race {i:00000}"),
                    ValuesJson = "{}",
                });
            }
            response.Documents.Add(all.Skip(request.Offset).Take(request.Limit));
        }
        else if (request.TypeCode == PetsExtension.Trait)
        {
            response.Documents.Add(new Document { DocumentId = Calm, Label = "Calme", Labels = { ["fr"] = "Calme", ["en"] = "Calm" }, ValuesJson = "{}" });
            response.Documents.Add(new Document { DocumentId = Bites, Label = "Mord", Labels = { ["en"] = "Bites" }, ValuesJson = $$"""{"species":["{{Dog}}"],"alert":true}""" });
        }
        return response;
    }

    /// <summary>Species and traits in the window's language; without a label in that language, the company's.</summary>
    [Fact]
    public async Task Reference_lists_are_named_in_the_window_languageAsync()
    {
        await using PostScreen screen = await PostScreen.OpenAsync(Pets(), new PostScreenOptions { PostLabel = "Caisse boutique", Culture = CultureInfo.GetCultureInfo("en-CA") });

        PetReference english = await PetReference.LoadAsync(screen, Lang.English);
        PetReference french = await PetReference.LoadAsync(screen, Lang.French);

        Assert.Equal("Dog", english.LabelOf(Guid.Parse(Dog)));
        Assert.Equal("Chien", french.LabelOf(Guid.Parse(Dog)));
        Assert.Equal("Bites", english.LabelOf(Guid.Parse(Bites)));
        Assert.Equal("Mord", french.LabelOf(Guid.Parse(Bites)));
        PetOption labrador = Assert.Single(english.BreedsOf(Guid.Parse(Dog)));
        Assert.Equal("Labrador", english.Label(labrador));
        Assert.Equal("Labrador", labrador.BaseLabel);
        Assert.True(english.IsAlert(Guid.Parse(Bites)));
        Assert.False(english.IsAlert(Guid.Parse(Calm)));
        Assert.Equal(2, english.TraitsOf(Guid.Parse(Dog)).Count());
        Assert.Single(english.TraitsOf(null));
    }

    /// <summary>Age is counted on the store's day (<c>business_day</c>), not the post's UTC day, and said in the window's language.</summary>
    [Fact]
    public async Task A_pet_is_described_on_the_store_dayAsync()
    {
        await using PostScreen screen = await PostScreen.OpenAsync(Pets(), new PostScreenOptions { PostLabel = "Caisse boutique" });
        PetReference english = await PetReference.LoadAsync(screen, Lang.English);
        PetReference french = await PetReference.LoadAsync(screen, Lang.French);
        PetView pet = new() { SpeciesId = Guid.Parse(Dog), BreedId = Guid.Parse(Labrador), BirthDate = new DateOnly(2023, 11, 14) };

        Assert.Equal(new DateOnly(2026, 11, 13), english.Today);
        Assert.Equal("Dog · Labrador · 2 years", english.Describe(pet, Lang.English));
        Assert.StartsWith("Chien · Labrador · ", french.Describe(pet, Lang.French), StringComparison.Ordinal);
    }

    /// <summary>A full page asks for another: no breed is lost past 500.</summary>
    [Fact]
    public async Task Every_page_of_the_reference_lists_is_readAsync()
    {
        PostScreenTests.FakeLink link = Pets(extraBreeds: 520);
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        PetReference reference = await PetReference.LoadAsync(screen, Lang.French);

        Assert.Equal(521, reference.Breeds.Count);
        List<ListDocumentsRequest> breeds = [.. link.Requests.OfType<ListDocumentsRequest>().Where(r => r.TypeCode == PetsExtension.Breed)];
        Assert.Collection(breeds, r => Assert.Equal(0, r.Offset), r => Assert.Equal(500, r.Offset));
        Assert.All(breeds, r => Assert.Equal(500, r.Limit));
    }

    /// <summary>A customer's animals are read by the customer's identifier, deactivated ones included on request.</summary>
    [Fact]
    public async Task The_pets_of_a_customer_are_read_by_the_contractAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post().Reply<ListDocumentsRequest, ListDocumentsResponse>(_ => new ListDocumentsResponse
        {
            Documents = { new Document { DocumentId = Labrador, Label = "Rex", ValuesJson = """{"name":"Rex"}""", Status = "active", OwnerMemberId = Marie } },
        });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        List<PetView> pets = await PetReference.PetsOfAsync(screen, Guid.Parse(Marie), includeInactive: true);

        PetView rex = Assert.Single(pets);
        Assert.Equal("Rex", rex.Name);
        Assert.Equal(Guid.Parse(Marie), rex.OwnerMemberId);
        ListDocumentsRequest asked = Assert.Single(link.Requests.OfType<ListDocumentsRequest>());
        Assert.Equal(PetsExtension.Pet, asked.TypeCode);
        Assert.Equal(Marie, asked.MemberId);
        Assert.True(asked.IncludeInactive);
    }

    /// <summary>A reservation's state in plain words: open, completed, cancelled, or cancelled with an amount kept.</summary>
    [Theory]
    [InlineData("open", false, "En cours", "Open")]
    [InlineData("completed", false, "Terminée", "Completed")]
    [InlineData("cancelled", true, "Annulée", "Cancelled")]
    public async Task A_reservation_state_is_said_plainlyAsync(string status, bool cancelled, string french, string english)
    {
        await using PostScreen screen = await PostScreen.OpenAsync(PostScreenTests.Post(), new PostScreenOptions { PostLabel = "Caisse boutique" });
        Reservation reservation = new()
        {
            TransactionId = Marie,
            Number = "RV5000042",
            Status = status,
            Total = new Money { Cents = 5000 },
            Paid = new Money { Cents = 2000 },
            BalanceDue = new Money { Cents = status == "open" ? 3000 : 0 },
            CancelledAt = cancelled ? Timestamp.FromDateTime(new DateTime(2026, 11, 13, 15, 0, 0, DateTimeKind.Utc)) : null,
        };

        ReservationRow row = ReservationRow.From(reservation, screen.Format, Lang.French);

        Assert.Equal(french, row.State);
        Assert.Equal(english, ReservationRow.From(reservation, screen.Format, Lang.English).State);
        Assert.Equal(status == "open", row.Open);
        Assert.Equal(screen.Format.Cents(status == "open" ? 3000 : 0), row.Balance);
        Assert.Equal("-", row.Location);
        Assert.Equal(Guid.Parse(Marie), row.Id);
    }

    /// <summary>A cancellation that keeps paid items is completed and carries <c>cancelled_at</c>: its kept amount is shown.</summary>
    [Fact]
    public async Task A_cancellation_that_kept_lines_says_what_was_keptAsync()
    {
        await using PostScreen screen = await PostScreen.OpenAsync(PostScreenTests.Post(), new PostScreenOptions { PostLabel = "Caisse boutique" });
        Reservation reservation = new()
        {
            Status = "completed",
            Total = new Money { Cents = 1500 },
            CancelledAt = Timestamp.FromDateTime(new DateTime(2026, 11, 13, 15, 0, 0, DateTimeKind.Utc)),
            LocationName = "Cage 3",
        };

        ReservationRow row = ReservationRow.From(reservation, screen.Format, Lang.French);

        Assert.Equal("Annulée, " + screen.Format.Cents(1500) + " gardé", row.State);
        Assert.Equal("Cage 3", row.Location);
        Assert.False(row.Open);
    }

    [Theory]
    [InlineData(AppointmentStatus.Booked, "Réservé", "Booked")]
    [InlineData(AppointmentStatus.NoShow, "Absent", "No-show")]
    [InlineData(AppointmentStatus.Cancelled, "Annulée", "Cancelled")]
    [InlineData(AppointmentStatus.Unspecified, "", "")]
    public void An_appointment_status_of_the_contract_is_said_plainly(AppointmentStatus status, string french, string english)
    {
        Assert.Equal(french, StatusText.Of(status, Lang.French));
        Assert.Equal(english, StatusText.Of(status, Lang.English));
    }

    /// <summary>The file handed to the screen keeps its type, given in the first chunk.</summary>
    [Fact]
    public async Task A_file_read_keeps_its_content_typeAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post().Finite(
            new CustomerFileChunk { FileName = "rex.jpg", ContentType = "image/jpeg", TotalBytes = 3, Content = ByteString.CopyFrom(1, 2) },
            new CustomerFileChunk { Content = ByteString.CopyFrom(3) });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        CustomerFileContent content = await CustomerFiles.ReadAsync(screen, "019a0000-0000-7000-8000-0000000f0009");

        Assert.Equal("image/jpeg", content.ContentType);
        Assert.Equal(new byte[] { 1, 2, 3 }, content.Content.ToArray());
    }

    /// <summary>A document's date is a day, kept at UTC midnight: it is read back as is, with no time zone.</summary>
    [Fact]
    public void A_document_day_is_kept_at_utc_midnight()
    {
        Timestamp kept = CustomerFiles.DateOf(new DateOnly(2026, 10, 16));

        Assert.Equal(new DateTime(2026, 10, 16, 0, 0, 0, DateTimeKind.Utc), kept.ToDateTime());
        Assert.Equal(new DateOnly(2026, 10, 16), CustomerFiles.DayOf(kept));
        Assert.Null(CustomerFiles.DayOf(null));
    }

    /// <summary>A chosen customer keeps their identifier; without a phone, nothing is offered for the appointment.</summary>
    [Fact]
    public void A_chosen_customer_comes_from_the_record_of_the_contract()
    {
        CustomerChoice choice = CustomerChoice.From(new Member { MemberId = Marie, DisplayName = "Marie Tremblay", Phone = " " });

        Assert.Equal(Guid.Parse(Marie), choice.Id);
        Assert.Equal("Marie Tremblay", choice.DisplayName);
        Assert.Null(choice.Phone);
    }
}
