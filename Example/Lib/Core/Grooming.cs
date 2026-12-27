using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace SimplePetStore.Core;

/// <summary>
/// The grooming salon's agenda: appointments of a day, their status, booking in a free slot, and checkout (the
/// appointment's service goes into the shared cart and is paid like any sale; the sale completes the appointment).
/// <para>
/// Days are the store's days, never the machine's time zone: the register converts a day's start to an instant
/// (<c>SessionClockService.ToUtc</c>) and <see cref="StillDeepPost.Format"/> shows instants at the store's wall time.
/// </para>
/// </summary>
public sealed class Grooming(StillDeepPost post)
{
    /// <summary>Today, for the store (<c>SessionClock.business_day</c>).</summary>
    public async Task<DateTime> TodayAsync()
    {
        SessionClock clock = await post.Client.SessionClock.GetClockAsync(new SessionClockRequest());
        return DateTime.TryParseExact(clock.BusinessDay, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day)
            ? day
            : DateTime.Today;
    }

    /// <summary>Appointments of a day, cancelled ones included (<c>AppointmentService.ListAppointments</c>), by start time.</summary>
    public async Task<IReadOnlyList<Appointment>> DayAsync(DateTime day)
    {
        (Timestamp from, Timestamp to) = await DayWindowAsync(day);
        ListAppointmentsResponse found = await post.Client.Appointment.ListAppointmentsAsync(new ListAppointmentsRequest
        {
            From = from,
            To = to,
            IncludeCancelled = true,
        });
        return [.. found.Items.OrderBy(a => a.StartsAt)];
    }

    /// <summary>
    /// New status of an appointment (<c>AppointmentService.UpdateAppointment</c>): arrived (<c>InProgress</c>), no-show,
    /// cancelled, or booked again. The register refuses a change that is not allowed.
    /// </summary>
    public Task SetStatusAsync(string appointmentId, AppointmentStatus status)
        => post.Client.Appointment.UpdateAppointmentAsync(new UpdateAppointmentRequest { AppointmentId = appointmentId, Status = status }).ResponseAsync;

    /// <summary>
    /// Checkout: the appointment's customer becomes the sale's customer when it has none, then the service goes into the
    /// cart tied to the appointment (<c>AddItem.service_appointment_id</c>) and to the pet (subject). Paying the sale
    /// completes the appointment.
    /// </summary>
    public async Task CheckOutAsync(Appointment appointment)
    {
        ArgumentNullException.ThrowIfNull(appointment);
        if (appointment.ReservationNumber.Length > 0 && appointment.TransactionId.Length > 0)
        {
            // Held by a reservation (with its other lines and deposit): the reservation itself comes back as the sale.
            await post.Sale.ResumeReservationAsync(appointment.TransactionId);
            return;
        }
        if (appointment.MemberId.Length > 0 && post.Sale.Current is not { MemberId.Length: > 0 })
        {
            await post.Sale.SetCustomerAsync(appointment.MemberId);
        }
        // The sale belongs to another customer: the line keeps the appointment's customer (AddItem.line_member_id).
        string saleCustomer = post.Sale.Current?.MemberId ?? string.Empty;
        string lineMember = appointment.MemberId.Length > 0
            && !string.Equals(appointment.MemberId, saleCustomer, StringComparison.OrdinalIgnoreCase) ? appointment.MemberId : string.Empty;
        await post.Sale.ChangeAsync((cartId, answers) => post.Client.Sales.AddItemAsync(new AddItemRequest
        {
            CartId = cartId,
            ProductId = appointment.ServiceProductId,
            LineMemberId = lineMember,
            Quantity = new Quantity { MilliUnits = 1000 },
            ServiceAppointmentId = appointment.AppointmentId,
            SubjectDocumentId = appointment.SubjectDocumentId,
            SubjectLabel = appointment.SubjectLabel,
            Answers = { answers },
        }).ResponseAsync, create: true);
    }

    /// <summary>Services that can be booked (<c>CatalogService.SearchProducts</c>, bookable services only).</summary>
    public async Task<IReadOnlyList<Product>> ServicesAsync()
    {
        List<Product> services = [];
        for (int page = 1; ; page++)
        {
            SearchProductsResponse read = await post.Client.Catalog.SearchProductsAsync(new SearchProductsRequest
            {
                ProductKind = "service",
                OnlyBookableServices = true,
                OnlyActive = true,
                Pagination = new Pagination { Page = page, PageSize = 100 },
            });
            services.AddRange(read.Items);
            if (read.Items.Count == 0 || page >= (read.PageInfo?.TotalPages ?? 1)) return services;
        }
    }

    /// <summary>Free slots of a service on a day, with the employee who would do it (<c>AppointmentService.GetAvailability</c>).</summary>
    public async Task<IReadOnlyList<AvailableSlot>> FreeSlotsAsync(string serviceProductId, DateTime day)
    {
        (Timestamp from, Timestamp to) = await DayWindowAsync(day);
        GetAvailabilityResponse availability = await post.Client.Appointment.GetAvailabilityAsync(
            new GetAvailabilityRequest { ServiceProductId = serviceProductId, From = from, To = to });
        return availability.Slots;
    }

    /// <summary>Books a slot for a customer (<c>AppointmentService.CreateAppointment</c>); a slot taken meanwhile is refused.</summary>
    /// <param name="petId">The pet groomed (a Pets record of the customer), or empty.</param>
    public async Task<Appointment> BookAsync(string serviceProductId, AvailableSlot slot, Member customer, string petId, string notes)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(customer);
        AppointmentResponse booked = await post.Client.Appointment.CreateAppointmentAsync(new CreateAppointmentRequest
        {
            ServiceProductId = serviceProductId,
            AssignedUserId = slot.UserId,
            StartsAt = slot.StartsAt,
            MemberId = customer.MemberId,
            CustomerName = customer.DisplayName,
            CustomerPhone = customer.Phone,
            Notes = notes,
            SubjectDocumentId = petId,
            IdempotencyKey = Guid.CreateVersion7().ToString(),
        });
        return booked.Appointment;
    }

    /// <summary>
    /// Start of <paramref name="day"/> and of the next day, as instants given by the register in the store's time zone (a
    /// daylight-saving day lasts 23 or 25 hours: never add 24 hours here).
    /// </summary>
    private async Task<(Timestamp From, Timestamp To)> DayWindowAsync(DateTime day)
    {
        try
        {
            SessionToUtcResponse instants = await post.Client.SessionClock.ToUtcAsync(new SessionToUtcRequest
            {
                Walls = { Wall(day), Wall(day.AddDays(1)) },
                Source = SessionTimeSource.Post,
            });
            return (instants.Instants[0], instants.Instants[1]);
        }
        catch (Grpc.Core.RpcException ex) when (Refusal.Of(ex).Code == "post_zones_unknown")
        {
            // A post that never read its time zones yet: UTC days, like the register.
            return (Timestamp.FromDateTime(DateTime.SpecifyKind(day.Date, DateTimeKind.Utc)),
                Timestamp.FromDateTime(DateTime.SpecifyKind(day.Date.AddDays(1), DateTimeKind.Utc)));
        }
    }

    private static string Wall(DateTime day) => day.Date.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
}
