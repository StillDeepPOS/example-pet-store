using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Every call the shift closing dialog (<see cref="ShiftCloseDialog"/>) makes to the POS core. No display code here: the
/// core computes what is expected, the counted total and the differences; the dialog only shows them.
/// </summary>
public sealed class ShiftCloseCore(PostScreen screen)
{
    /// <summary>What the core expects in the drawer for each payment method of the shift.</summary>
    public async Task<ShiftClosing> PrepareAsync(string shiftId)
        => await screen.Client.Shift.PrepareCloseShiftAsync(new PrepareCloseShiftRequest { ShiftId = shiftId });

    /// <summary>The counted total of what was typed so far, as the core adds it up.</summary>
    public async Task<ShiftClosing> CountAsync(string shiftId, IEnumerable<DeclaredDeposit> declared)
    {
        PrepareCloseShiftRequest request = new() { ShiftId = shiftId };
        request.Declared.AddRange(declared);
        return await screen.Client.Shift.PrepareCloseShiftAsync(request);
    }

    /// <summary>Closes the shift with the amounts counted for each payment method.</summary>
    public async Task<CloseShiftResponse> CloseAsync(CloseShiftRequest request)
        => await screen.Client.Shift.CloseShiftAsync(request);

    /// <summary>Signs the employee out once the shift is closed.</summary>
    public async Task SignOutAsync()
        => await screen.Client.Session.SignOutAsync(new SessionSignOutRequest());
}
