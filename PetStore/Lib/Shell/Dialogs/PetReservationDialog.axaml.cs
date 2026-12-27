using System.Globalization;
using System.Text.Json.Nodes;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Reserving an animal for a customer: due date offered and bounds by the Pets extension (<c>pets.sale_reserve_terms</c>),
/// reservation through <c>pets.sale_reserve</c>; returns the reservation number, or null if the dialog is closed without
/// reserving.
/// </summary>
[RequiresPermission("pets.pet.edit")]
public partial class PetReservationDialog : PosDialog
{
    private readonly PetView _pet;
    private readonly Guid _memberId;
    private readonly Guid _reservationId = Guid.CreateVersion7();

    /// <summary>Every call this dialog makes to the POS core (PetReservationDialog.Core.cs).</summary>
    private readonly PetReservationCore _core;

    private PetReservationDialog(PosContext context, PetView pet, Guid memberId, string memberName, PetReservationTerms terms) : base(context)
    {
        _core = new PetReservationCore(context.Screen);
        _pet = pet;
        _memberId = memberId;
        InitializeComponent();
        Title = L("Réserver l'animal", "Reserve animal");
        PetText.Text = pet.Name + (pet.SalePriceCents is { } price ? " — " + Screen.Format.Cents(price) : string.Empty);
        MemberText.Text = memberName;
        UntilLabel.Text = L("Réserver jusqu'au (inclus)", "Reserve through (inclusive)");
        Until.DisplayDateStart = terms.Earliest.ToDateTime(TimeOnly.MinValue);
        Until.DisplayDateEnd = terms.Latest.ToDateTime(TimeOnly.MinValue);
        Until.SelectedDate = terms.Default.ToDateTime(TimeOnly.MinValue);
        Help.Text = L("La réservation conserve le propriétaire actuel. Le transfert a lieu au paiement de l'adoption.",
            "The reservation keeps the current owner. The transfer happens when the adoption is paid.");
        SetFooter(L("Réserver", "Reserve"), SaveAsync);
    }

    /// <summary>Opens the reservation within the bounds the extension gives for this animal; a read refusal goes up.</summary>
    public static async Task<string?> ShowAsync(PosContext context, PetView pet, Guid member, string memberName)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(pet);
        PetReservationTerms terms = await new PetReservationCore(context.Screen).TermsAsync(pet);
        return await context.ShowDialogAsync<string>(new PetReservationDialog(context, pet, member, memberName, terms));
    }

    private async Task SaveAsync()
    {
        if (Until.SelectedDate is not { } chosen)
        {
            Fail(L("Choisissez la date de fin de la réservation.", "Choose the end date of the reservation."));
            return;
        }
        try
        {
            await _core.ReserveAsync(_pet, _reservationId, _memberId, DateOnly.FromDateTime(chosen));
        }
        catch (RpcException ex)
        {
            Fail(Screen.Explain(ex));
            return;
        }
        Close(_reservationId.ToString("D"));
    }
}
