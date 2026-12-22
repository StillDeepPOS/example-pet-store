using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the agenda (<see cref="AgendaView"/>, grooming salon and dog walks) makes to the POS core itself. Days and
/// services have their own readers (<see cref="AgendaDays"/>, <see cref="ServiceFamilies"/>). No display code here.
/// </summary>
public sealed class AgendaCore(PostScreen screen)
{
    /// <summary>Appointments between two moments of the post's clock.</summary>
    public async Task<ListAppointmentsResponse> AppointmentsAsync(Timestamp from, Timestamp to)
        => await screen.Client.Appointment.ListAppointmentsAsync(new ListAppointmentsRequest { From = from, To = to });

    /// <summary>Can the signed-in employee sell this service (qualification, active, priced)? The core decides.</summary>
    public async Task<SaleSellableResponse> CheckSellableAsync(string productId)
        => await screen.Client.Sales.CheckSellableAsync(new SaleSellableRequest { ProductId = productId });

    /// <summary>New status of an appointment (done, no-show, cancelled, or booked again).</summary>
    public async Task SetStatusAsync(string appointmentId, AppointmentStatus status)
        => await screen.Client.Appointment.UpdateAppointmentAsync(new UpdateAppointmentRequest { AppointmentId = appointmentId, Status = status });
}
