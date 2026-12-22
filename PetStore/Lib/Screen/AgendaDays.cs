using System.Globalization;
using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// The days of the salon agenda in the post's time, never in the machine's time zone: an appointment's wall-clock time through
/// the engine's time-zone rules (<c>PostScreen.Format</c>), today through the machine's clock corrected by its offset from
/// the post's clock (<c>SessionClock.machine_offset_ms</c>, read again when the post's clock changes), the bounds of a period
/// as instants returned by the post (<c>SessionClockService.ToUtc</c>). A daylight-saving day lasts 23 or 25 hours: the post
/// knows it, the screen never counts 24 hours itself. A post that never read its time zone: UTC days, like the register.
/// The bounds of the invoice history period are read the same way.
/// </summary>
public static class AgendaDays
{
    /// <summary>Refusal of a conversion on a post that has not read its time zones yet.</summary>
    internal const string ZonesUnknown = "post_zones_unknown";

    /// <summary>The post's current day, at midnight.</summary>
    public static DateTime Today(PostScreen screen) => Today(screen, TimeProvider.System);

    /// <param name="machine">This machine's clock (a test bench gives its own).</param>
    internal static DateTime Today(PostScreen screen, TimeProvider machine)
    {
        DateTime now = UtcNow(screen, machine);
        return screen.Format.Wall(Timestamp.FromDateTime(now)).Date;
    }

    /// <summary>The current instant in the post's time (UTC): the machine's clock corrected by its offset.</summary>
    public static DateTime UtcNow(PostScreen screen) => UtcNow(screen, TimeProvider.System);

    /// <param name="machine">This machine's clock (a test bench gives its own).</param>
    internal static DateTime UtcNow(PostScreen screen, TimeProvider machine)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(machine);
        SessionClock clock = screen.Clock;
        TimeSpan offset = clock.MachineOffsetKnown ? TimeSpan.FromMilliseconds(clock.MachineOffsetMs) : TimeSpan.Zero;
        return machine.GetUtcNow().UtcDateTime + offset;
    }

    /// <summary>An engine instant in the post's wall-clock time.</summary>
    public static DateTime Local(PostScreen screen, Timestamp at)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(at);
        return screen.Format.Wall(at);
    }

    /// <summary>
    /// From the start of day <paramref name="first"/> to the start of day <paramref name="end"/> (excluded), as instants
    /// returned by the post in its time zone. Throws <see cref="RpcException"/> when the post refuses or does not answer.
    /// </summary>
    public static async Task<(Timestamp From, Timestamp To)> WindowAsync(PostScreen screen, DateTime first, DateTime end, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(screen);
        try
        {
            SessionToUtcResponse instants = await screen.Client.SessionClock.ToUtcAsync(new SessionToUtcRequest
            {
                Walls = { Wall(first), Wall(end) },
                Source = SessionTimeSource.Post,
            }, cancellationToken: ct).ConfigureAwait(false);
            return (instants.Instants[0], instants.Instants[1]);
        }
        catch (RpcException ex) when (Refusal.Of(ex).Code == ZonesUnknown)
        {
            return (Utc(first), Utc(end));
        }
    }

    /// <summary>
    /// Start of day <paramref name="day"/> in the post's time, as an instant returned by it (a single bound of a period).
    /// Throws <see cref="RpcException"/> when the post refuses or does not answer.
    /// </summary>
    public static async Task<Timestamp> StartAsync(PostScreen screen, DateTime day, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(screen);
        try
        {
            SessionToUtcResponse instants = await screen.Client.SessionClock.ToUtcAsync(new SessionToUtcRequest
            {
                Walls = { Wall(day) },
                Source = SessionTimeSource.Post,
            }, cancellationToken: ct).ConfigureAwait(false);
            return instants.Instants[0];
        }
        catch (RpcException ex) when (Refusal.Of(ex).Code == ZonesUnknown)
        {
            return Utc(day);
        }
    }

    private static string Wall(DateTime day) => day.Date.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

    private static Timestamp Utc(DateTime day) => Timestamp.FromDateTime(DateTime.SpecifyKind(day.Date, DateTimeKind.Utc));
}
