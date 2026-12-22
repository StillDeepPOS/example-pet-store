using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the pause screen (<see cref="PauseView"/>) makes to the POS core. No display code here: the resumed shift
/// comes back through the post's session (<c>PostScreen.Session</c>), and a refusal as an <c>RpcException</c>.
/// </summary>
public sealed class PauseCore(PostScreen screen)
{
    /// <summary>Resumes the paused shift with the employee's password.</summary>
    public async Task ResumeAsync(string shiftId, string password)
        => await screen.Client.Shift.ResumeShiftAsync(new ResumeShiftRequest { ShiftId = shiftId, Mode = AuthMode.Password, Password = password });

    /// <summary>Resumes the paused shift with the employee's scanned badge.</summary>
    public async Task ResumeWithBadgeAsync(string shiftId, string badgeCode)
        => await screen.Client.Shift.ResumeShiftAsync(new ResumeShiftRequest { ShiftId = shiftId, Mode = AuthMode.Barcode, Barcode = badgeCode });

    /// <summary>Signs the employee out: another employee can sign in.</summary>
    public async Task SignOutAsync()
        => await screen.Client.Session.SignOutAsync(new SessionSignOutRequest());
}
