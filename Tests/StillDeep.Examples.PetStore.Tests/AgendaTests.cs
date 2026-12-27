using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Salon agenda on the contract, over a simulated link like <see cref="PostScreenTests"/>: days in the post's time across
/// the clock change, period bounds returned by the post, the post's day when the machine runs late, appointment
/// sent to the sale. No engine runs; the screens themselves are checked by running the posts.
/// </summary>
public sealed class AgendaTests
{
    private const string Grooming = "019a0000-0000-7000-8000-0000000a0001";
    private const string Marie = "019a0000-0000-7000-8000-0000000f0001";
    private const string Biscuit = "019a0000-0000-7000-8000-0000000d0001";
    private const string Reservation = "019a0000-0000-7000-8000-0000000e0001";

    /// <summary>Toronto in 2026: daylight time from March 8 to November 1, 2 a.m. local.</summary>
    private static PostScreenTests.FakeLink Toronto(long machineOffsetMs = 0)
        => PostScreenTests.Post()
            .Reply<SessionClockRequest, SessionClock>(_ => new SessionClock
            {
                ZonesKnown = true,
                ServerZone = "America/Toronto",
                PostZone = "America/Toronto",
                MachineOffsetKnown = true,
                MachineOffsetMs = machineOffsetMs,
            })
            .Reply<SessionZoneRulesRequest, SessionZoneRulesResponse>(_ => new SessionZoneRulesResponse
            {
                Rules =
                {
                    new SessionZoneRules
                    {
                        Zone = "America/Toronto",
                        FirstUtcOffsetSeconds = -5 * 3600,
                        Changes =
                        {
                            new SessionZoneChange { At = Utc(2026, 3, 8, 7, 0), UtcOffsetSeconds = -4 * 3600 },
                            new SessionZoneChange { At = Utc(2026, 11, 1, 6, 0), UtcOffsetSeconds = -5 * 3600 },
                        },
                    },
                },
            });

    private static Timestamp Utc(int year, int month, int day, int hour, int minute)
        => Timestamp.FromDateTime(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc));

    private static Task<PostScreen> OpenAsync(PostScreenTests.FakeLink link)
        => PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Poste toilettage" });

    /// <summary>
    /// November 1 lasts 25 hours: 1:30 happens twice, and a 9:00 appointment stays at 9:00 on both sides of the
    /// change. Each appointment falls on its wall-clock day, never on the UTC day.
    /// </summary>
    [Theory]
    [InlineData(2026, 10, 31, 13, 0, "2026-10-31 09:00")]
    [InlineData(2026, 11, 1, 5, 30, "2026-11-01 01:30")]
    [InlineData(2026, 11, 1, 6, 30, "2026-11-01 01:30")]
    [InlineData(2026, 11, 1, 14, 0, "2026-11-01 09:00")]
    [InlineData(2026, 11, 2, 4, 30, "2026-11-01 23:30")]
    public async Task An_appointment_falls_on_its_wall_day_across_the_time_changeAsync(int year, int month, int day, int hour, int minute, string wall)
    {
        await using PostScreen screen = await OpenAsync(Toronto());

        DateTime local = AgendaDays.Local(screen, Utc(year, month, day, hour, minute));

        Assert.Equal(wall, local.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>A period's bounds are the post's midnights, converted by the post (its time zone): the screen counts no hours.</summary>
    [Fact]
    public async Task The_window_of_a_day_comes_from_the_postAsync()
    {
        PostScreenTests.FakeLink link = Toronto().Reply<SessionToUtcRequest, SessionToUtcResponse>(_ => new SessionToUtcResponse
        {
            Zone = "America/Toronto",
            Instants = { Utc(2026, 11, 1, 4, 0), Utc(2026, 11, 2, 5, 0) },
        });
        await using PostScreen screen = await OpenAsync(link);

        (Timestamp from, Timestamp to) = await AgendaDays.WindowAsync(screen, new DateTime(2026, 11, 1, 15, 45, 0), new DateTime(2026, 11, 2));

        SessionToUtcRequest asked = Assert.Single(link.Requests.OfType<SessionToUtcRequest>());
        Assert.Equal(["2026-11-01T00:00:00", "2026-11-02T00:00:00"], asked.Walls);
        Assert.Equal(SessionTimeSource.Post, asked.Source);
        Assert.Equal(Utc(2026, 11, 1, 4, 0), from);
        Assert.Equal(Utc(2026, 11, 2, 5, 0), to);
        Assert.Equal(TimeSpan.FromHours(25), to.ToDateTime() - from.ToDateTime());
    }

    /// <summary>New post that never read its time zone (<c>post_zones_unknown</c>): UTC days, like the register.</summary>
    [Fact]
    public async Task A_post_without_its_zones_reads_utc_daysAsync()
    {
        PostScreenTests.FakeLink link = Toronto().Reply<SessionToUtcRequest, SessionToUtcResponse>(_ => throw PostScreenTests.Refused(AgendaDays.ZonesUnknown));
        await using PostScreen screen = await OpenAsync(link);

        (Timestamp from, Timestamp to) = await AgendaDays.WindowAsync(screen, new DateTime(2026, 11, 13), new DateTime(2026, 11, 14));

        Assert.Equal(Utc(2026, 11, 13, 0, 0), from);
        Assert.Equal(Utc(2026, 11, 14, 0, 0), to);
    }

    /// <summary>Any other refusal of the post reaches the screen: it says so, it does not guess the days.</summary>
    [Fact]
    public async Task Another_refusal_reaches_the_screenAsync()
    {
        PostScreenTests.FakeLink link = Toronto().Reply<SessionToUtcRequest, SessionToUtcResponse>(_ => throw PostScreenTests.Refused("shift_closed"));
        await using PostScreen screen = await OpenAsync(link);

        Grpc.Core.RpcException refused = await Assert.ThrowsAsync<Grpc.Core.RpcException>(
            () => AgendaDays.WindowAsync(screen, new DateTime(2026, 11, 13), new DateTime(2026, 11, 14)));

        Assert.Equal("Ce quart est fermé.", screen.Explain(refused));
    }

    /// <summary>
    /// Today is the post's day: the machine's time plus its offset (<c>machine_offset_ms</c>), in the post's time
    /// zone. 11:30 p.m. in Toronto on the 13th; a machine one hour late is already the 14th for the post.
    /// </summary>
    [Theory]
    [InlineData(0, 13)]
    [InlineData(3_600_000, 14)]
    public async Task Today_is_the_day_of_the_postAsync(long machineOffsetMs, int day)
    {
        await using PostScreen screen = await OpenAsync(Toronto(machineOffsetMs));

        DateTime today = AgendaDays.Today(screen, new FixedTime(new DateTimeOffset(2026, 11, 14, 4, 30, 0, TimeSpan.Zero)));

        Assert.Equal(new DateTime(2026, 11, day), today);
    }

    /// <summary>An appointment held by a reservation sends the reservation (its <c>transaction_id</c>) to the register.</summary>
    [Fact]
    public void A_reserved_appointment_goes_back_to_its_reservation()
    {
        SaleAppointment sale = SaleAppointment.From(new Appointment
        {
            AppointmentId = Grooming,
            ServiceProductId = "42",
            ServiceName = "Toilettage",
            MemberId = Marie,
            MemberDisplayName = "Marie Tremblay",
            SubjectDocumentId = Biscuit,
            SubjectLabel = "Biscuit",
            TransactionId = Reservation,
            ReservationNumber = "RV5000042",
            ReservationBalanceDue = new Money { Cents = 2_500 },
        });

        Assert.Equal(Guid.Parse(Grooming), sale.Id);
        Assert.Equal(42L, sale.ServiceProductId);
        Assert.Equal(Guid.Parse(Marie), sale.MemberId);
        Assert.Equal("Marie Tremblay", sale.MemberName);
        Assert.Equal(Guid.Parse(Biscuit), sale.SubjectDocumentId);
        Assert.Equal("Biscuit", sale.SubjectLabel);
        Assert.Equal(Guid.Parse(Reservation), sale.ReservationId);
    }

    /// <summary>Walk-in customer, no animal and no reservation: the sale charges the service alone; a sale already linked is not a reservation.</summary>
    [Fact]
    public void A_walk_in_appointment_is_sold_alone()
    {
        SaleAppointment sale = SaleAppointment.From(new Appointment
        {
            AppointmentId = Grooming,
            ServiceProductId = "42",
            ServiceName = "Toilettage",
            CustomerName = "Paul",
            TransactionId = Reservation,
        });

        Assert.Null(sale.MemberId);
        Assert.Null(sale.MemberName);
        Assert.Null(sale.SubjectDocumentId);
        Assert.Null(sale.SubjectLabel);
        Assert.Null(sale.ReservationId);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
