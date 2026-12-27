using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the shift opening screen (<see cref="ShiftOpenView"/>) makes to the POS core. No display code here: the new
/// shift state comes back through the post's session (<c>PostScreen.Session</c>), and a refusal as an <c>RpcException</c>.
/// </summary>
public sealed class ShiftOpenCore(PostScreen screen)
{
    /// <summary>
    /// Opens the shift of the signed-in employee with this opening float. The same <paramref name="idempotencyKey"/> on a
    /// retry after a cut link finds the shift already opened instead of opening a second one.
    /// </summary>
    public async Task OpenAsync(string userId, Money openingCash, string idempotencyKey)
        => await screen.Client.Shift.OpenShiftAsync(new OpenShiftRequest { UserId = userId, OpeningCash = openingCash, IdempotencyKey = idempotencyKey });

    /// <summary>Opens the shift of the employee whose badge was scanned, with this opening float.</summary>
    public async Task OpenWithBadgeAsync(string badgeCode, Money openingCash, string idempotencyKey)
        => await screen.Client.Shift.OpenShiftAsync(new OpenShiftRequest
        {
            Mode = AuthMode.Barcode,
            Barcode = badgeCode,
            OpeningCash = openingCash,
            IdempotencyKey = idempotencyKey,
        });

    /// <summary>Resumes the employee's paused shift on this post.</summary>
    public async Task ResumeAsync(string shiftId)
        => await screen.Client.Shift.ResumeShiftAsync(new ResumeShiftRequest { ShiftId = shiftId });

    /// <summary>Reads again whether the employee's shift is open or paused on another post.</summary>
    public async Task RefreshShiftElsewhereAsync()
        => await screen.Client.Session.RefreshShiftElsewhereAsync(new SessionRefreshElsewhereRequest());

    /// <summary>Signs the employee out: another employee can sign in.</summary>
    public async Task SignOutAsync()
        => await screen.Client.Session.SignOutAsync(new SessionSignOutRequest());
}
