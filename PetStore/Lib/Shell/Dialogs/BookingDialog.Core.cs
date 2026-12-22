using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>What the booking dialog sends to book an appointment: the slot chosen and who it is for.</summary>
public sealed record BookingForm(Guid? MemberId, string CustomerName, string CustomerPhone, string Notes, Guid? PetId);

/// <summary>
/// Every call the booking dialog (<see cref="BookingDialog"/>) makes to the POS core. No display code here: free slots,
/// who is qualified and double bookings are the core's decisions.
/// </summary>
public sealed class BookingCore(PostScreen screen)
{
    /// <summary>Free slots of a service between two moments of the post's clock.</summary>
    public async Task<GetAvailabilityResponse> AvailabilityAsync(string serviceProductId, Timestamp from, Timestamp to)
        => await screen.Client.Appointment.GetAvailabilityAsync(new GetAvailabilityRequest { ServiceProductId = serviceProductId, From = from, To = to });

    /// <summary>Customers whose fields contain every typed word.</summary>
    public async Task<SearchMembersResponse> SearchCustomersAsync(string text, int pageSize)
        => await screen.Client.Member.SearchMembersAsync(new SearchMembersRequest
        {
            FreeText = text,
            Pagination = new Pagination { Page = 1, PageSize = pageSize },
        });

    /// <summary>Books the slot; each booking gets its own idempotency key, so a resent request does not book twice.</summary>
    public async Task<AppointmentResponse> BookAsync(string serviceProductId, AvailableSlot slot, BookingForm form)
        => await screen.Client.Appointment.CreateAppointmentAsync(new CreateAppointmentRequest
        {
            ServiceProductId = serviceProductId,
            AssignedUserId = slot.UserId,
            StartsAt = slot.StartsAt,
            MemberId = form.MemberId is { } member ? ContractIds.Text(member) : string.Empty,
            CustomerName = form.CustomerName,
            CustomerPhone = form.CustomerPhone,
            Notes = form.Notes,
            IdempotencyKey = ContractIds.Text(Guid.CreateVersion7()),
            SubjectDocumentId = form.PetId is { } pet ? ContractIds.Text(pet) : string.Empty,
        });
}
