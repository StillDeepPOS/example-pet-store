using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Does a screen or a dialog open for the signed-in employee: the rule declared by the view
/// (<see cref="PageAccessAttribute"/>, <c>RequiresPermission</c> with <c>OthersPermission</c>) judged by
/// <see cref="PageAccess"/> on the rights the contract's session returns (<c>SessionState.permissions</c>), the same
/// decision as the posts and the Admin. The engine re-checks every sensitive call: this only decides the display.
/// </summary>
public static class SessionAccess
{
    /// <summary>Rights of the signed-in employee; anonymous without an employee (or for a service session).</summary>
    public static AccessRights RightsOf(SessionState? state)
        => SessionRights.SignedIn(state) && ContractIds.TryLong(state!.User.UserId, out long userId)
            ? AccessRights.Of(userId, state.Permissions)
            : AccessRights.Anonymous;

    public static bool CanView(SessionState? state, Type view)
        => PageAccess.Decide(view, RightsOf(state)) == PageAccessDecision.Allowed;

    /// <summary>View that shows what belongs to the employee <paramref name="ownerUserId"/> (contract id), a shift for example.</summary>
    public static bool CanView(SessionState? state, Type view, string ownerUserId)
        => PageAccess.Decide(PageAccess.RuleOf(view), RightsOf(state), ownerUserId) == PageAccessDecision.Allowed;
}
