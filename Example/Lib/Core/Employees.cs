using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Core;

/// <summary>
/// Who works on the post: the employees allowed here, sign in and sign out. The new session (employee, rights, shift)
/// comes back through <see cref="StillDeepPost.OnSessionChanged"/>, which tells the screen what to show next.
/// </summary>
public sealed class Employees(StillDeepPost post)
{
    /// <summary>An employee is signed in on this post.</summary>
    public bool SignedIn => SessionRights.SignedIn(post.Session);

    /// <summary>The employee signed in holds this right (for example <c>shift.force_close</c>): to show or hide a button.</summary>
    public bool Can(string permission) => SessionRights.Grants(post.Session, permission);

    /// <summary>
    /// The employee signed in may open this screen: each one declares its rule (<c>[RequiresPermission]</c>, <c>[SignedInPage]</c>,
    /// <c>[PublicPage]</c>), judged on the rights of the session; a screen without a rule never opens. The engine still checks each call.
    /// </summary>
    /// <param name="screen">The view or the dialog.</param>
    /// <param name="ownerUserId">The employee whose data it shows, for example the holder of the shift; null for nobody's.</param>
    public bool CanView(Type screen, string? ownerUserId = null)
        => PageAccess.Decide(PageAccess.RuleOf(screen), Rights(), ownerUserId) == PageAccessDecision.Allowed;

    private AccessRights Rights()
        => SignedIn && ContractIds.TryLong(post.Session.User.UserId, out long userId)
            ? AccessRights.Of(userId, post.Session.Permissions)
            : AccessRights.Anonymous;

    /// <summary>Employees who may sign in on this post (<c>UserService.ListUsersForPost</c>).</summary>
    public async Task<IReadOnlyList<UserSummary>> ListAsync()
        => (await post.Client.User.ListUsersForPostAsync(new ListUsersForPostRequest())).Items;

    /// <summary>Password of a demo post, shown on the sign-in screen; empty on a real post.</summary>
    public string DemoPassword => post.Local.DemoMode ? post.Local.DemoPassword : string.Empty;

    /// <summary>Signs in with login and password (<c>SessionService.SignIn</c>). A wrong password throws a refusal.</summary>
    public Task SignInAsync(string login, string password)
        => post.Client.Session.SignInAsync(new SessionSignInRequest { Mode = AuthMode.Password, Login = login, Password = password }).ResponseAsync;

    /// <summary>Signs out; the shift stays open for the next employee (<c>SessionService.SignOut</c>).</summary>
    public Task SignOutAsync() => post.Client.Session.SignOutAsync(new SessionSignOutRequest()).ResponseAsync;
}
