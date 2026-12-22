using Appointment = StillDeep.Intelligence.Contracts.V1.Appointment;
using ContractIds = StillDeep.Intelligence.Client.ContractIds;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Appointment to take payment for, as the agenda gives it to the sale: the service, the customer and the animal of the
/// appointment; a reservation that holds it comes back to the register in its place.
/// </summary>
/// <param name="ReservationId">Reservation (its <c>transaction_id</c>) that holds the appointment; null without a reservation.</param>
public sealed record SaleAppointment(
    Guid Id,
    long ServiceProductId,
    string ServiceName,
    Guid? MemberId,
    string? MemberName,
    Guid? SubjectDocumentId,
    string? SubjectLabel,
    Guid? ReservationId)
{
    /// <summary>
    /// The contract's appointment (<c>AppointmentService.ListAppointments</c>): held by an open reservation
    /// (<c>reservation_number</c>), its <c>transaction_id</c> is the one of the reservation to resume.
    /// </summary>
    public static SaleAppointment From(Appointment appointment)
    {
        ArgumentNullException.ThrowIfNull(appointment);
        return new(
            ContractIds.ToGuid(appointment.AppointmentId),
            ContractIds.ToLong(appointment.ServiceProductId),
            appointment.ServiceName,
            ContractIds.TryGuid(appointment.MemberId, out Guid member) ? member : null,
            appointment.MemberDisplayName.Length > 0 ? appointment.MemberDisplayName : null,
            ContractIds.TryGuid(appointment.SubjectDocumentId, out Guid subject) ? subject : null,
            appointment.SubjectLabel.Length > 0 ? appointment.SubjectLabel : null,
            appointment.ReservationNumber.Length > 0 && ContractIds.TryGuid(appointment.TransactionId, out Guid reservation) ? reservation : null);
    }
}
