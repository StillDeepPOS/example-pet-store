using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace SimplePetStore.Core;

/// <summary>
/// The shift of the employee: opened with the cash in the drawer, closed with a blind count of each payment method. The
/// register sends the open shift with every call (<c>x-shift-id</c>) by itself.
/// </summary>
public sealed class ShiftDesk(StillDeepPost post)
{
    /// <summary>Key of the opening, kept between tries: a lost answer never opens a second shift.</summary>
    private string _openingKey = Guid.CreateVersion7().ToString();

    /// <summary>The open shift of this post, or null.</summary>
    public Shift? Current => post.Session.Shift;

    /// <summary>Opening cash proposed by the register: the last amount declared on this post.</summary>
    public Money SuggestedOpeningCash => post.Session.SuggestedOpeningCash ?? new Money();

    /// <summary>The employee's shift is still open (or paused) on another post: it must be resumed or closed first.</summary>
    public Shift? Elsewhere => post.Session.ShiftElsewhere;

    /// <summary>The shift open elsewhere is paused and may move to this post (<see cref="ResumeHereAsync"/>).</summary>
    public bool CanResumeHere => post.Session.CanResumeHere;

    /// <summary>Opens the shift of the employee signed in, with <paramref name="openingCash"/> in the drawer (<c>ShiftService.OpenShift</c>).</summary>
    public async Task OpenAsync(Money openingCash)
    {
        try
        {
            await post.Client.Shift.OpenShiftAsync(new OpenShiftRequest
            {
                UserId = post.Session.User?.UserId ?? string.Empty,
                OpeningCash = openingCash,
                IdempotencyKey = _openingKey,
            });
            // Opened: the next shift of this program is another opening, with its own key.
            _openingKey = Guid.CreateVersion7().ToString();
        }
        catch (Grpc.Core.RpcException ex) when (!Refusal.Of(ex).LinkDown)
        {
            // Refused: nothing opened, the next try is a new opening. Link down: same key, the opening may have happened.
            _openingKey = Guid.CreateVersion7().ToString();
            throw;
        }
    }

    /// <summary>Moves the employee's paused shift from another post to this one, with its sales (<c>ShiftService.ResumeShift</c>).</summary>
    public Task ResumeHereAsync(string shiftId)
        => post.Client.Shift.ResumeShiftAsync(new ResumeShiftRequest { ShiftId = shiftId }).ResponseAsync;

    /// <summary>
    /// What to count before closing (<c>ShiftService.PrepareCloseShift</c>): one line per payment method, <c>ToCount</c>
    /// for the ones the employee counts (cash), and the total of the amounts typed so far, added up by the register.
    /// </summary>
    public async Task<ShiftClosing> PrepareCloseAsync(IEnumerable<DeclaredDeposit>? typed = null)
    {
        PrepareCloseShiftRequest request = new() { ShiftId = Current?.ShiftId ?? string.Empty };
        if (typed is not null) request.Declared.AddRange(typed);
        return await post.Client.Shift.PrepareCloseShiftAsync(request);
    }

    /// <summary>
    /// Closes the shift with the counted amounts (<c>ShiftService.CloseShift</c>). The answer holds the expected, declared and
    /// variance per method, computed by the register; the shift report prints by itself.
    /// </summary>
    public async Task<CloseShiftResponse> CloseAsync(string shiftId, IEnumerable<DeclaredDeposit> counted, string notes)
    {
        CloseShiftRequest request = new()
        {
            ShiftId = shiftId,
            Notes = notes,
            IdempotencyKey = Guid.CreateVersion7().ToString(),
            ClosedByUserId = post.Session.User?.UserId ?? string.Empty,
        };
        request.DeclaredDeposits.AddRange(counted);
        return await post.Client.Shift.CloseShiftAsync(request);
    }

    /// <summary>Pauses the shift: the post locks; an unpaid sale in progress is cancelled, a paid one is kept (<c>ShiftService.PauseShift</c>).</summary>
    public Task PauseAsync()
        => post.Client.Shift.PauseShiftAsync(new PauseShiftRequest { ShiftId = Current?.ShiftId ?? string.Empty, SettleSale = true }).ResponseAsync;

    /// <summary>Unlocks the paused shift of this post with the employee's password (<c>ShiftService.ResumeShift</c>).</summary>
    public Task ResumeAsync(string password)
        => post.Client.Shift.ResumeShiftAsync(new ResumeShiftRequest
        {
            ShiftId = Current?.ShiftId ?? string.Empty,
            Mode = AuthMode.Password,
            Password = password,
        }).ResponseAsync;

    /// <summary>The shift of this post is paused: the screen stays locked until <see cref="ResumeAsync"/>.</summary>
    public bool Paused => Current?.Status == ShiftStatus.Paused;
}
