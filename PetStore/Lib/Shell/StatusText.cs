using AppointmentStatus = StillDeep.Intelligence.Contracts.V1.AppointmentStatus;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>Technical status as a word readable at the counter, in the screen's language.</summary>
public static class StatusText
{
    public static string Of(string? status, Lang lang)
    {
        ArgumentNullException.ThrowIfNull(lang);
        return status switch
        {
            "reserved" => lang.L("Réservée", "Reserved"),
            "out" => lang.L("En cours", "Out"),
            "returned" => lang.L("Retournée", "Returned"),
            "lost" => lang.L("Perdue", "Lost"),
            "cancelled" => lang.L("Annulée", "Cancelled"),
            "booked" => lang.L("Réservé", "Booked"),
            "confirmed" => lang.L("Confirmé", "Confirmed"),
            "in_progress" => lang.L("En cours", "In progress"),
            "completed" => lang.L("Terminé", "Completed"),
            "no_show" => lang.L("Absent", "No-show"),
            "sale" => lang.L("Vente", "Sale"),
            "refund" => lang.L("Remboursement", "Refund"),
            "open" => lang.L("Ouvert", "Open"),
            "paused" => lang.L("En pause", "Paused"),
            "closed" => lang.L("Fermé", "Closed"),
            string other => other,
            _ => string.Empty,
        };
    }

    /// <summary>Status of a contract appointment, told like its technical word.</summary>
    public static string Of(AppointmentStatus status, Lang lang) => status switch
    {
        AppointmentStatus.Booked => Of("booked", lang),
        AppointmentStatus.Confirmed => Of("confirmed", lang),
        AppointmentStatus.InProgress => Of("in_progress", lang),
        AppointmentStatus.Completed => Of("completed", lang),
        AppointmentStatus.NoShow => Of("no_show", lang),
        AppointmentStatus.Cancelled => Of("cancelled", lang),
        _ => string.Empty,
    };
}
