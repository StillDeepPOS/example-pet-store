using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the sign-in screen (<see cref="LoginView"/>) makes to the POS core. No display code here: the signed-in
/// session comes back through the post's session (<c>PostScreen.Session</c>), and a refusal as an <c>RpcException</c>.
/// </summary>
public sealed class LoginCore(PostScreen screen)
{
    /// <summary>Employees who may sign in on this post.</summary>
    public async Task<IReadOnlyList<UserSummary>> UsersAsync()
        => (await screen.Client.User.ListUsersForPostAsync(new ListUsersForPostRequest())).Items;

    /// <summary>Signs in with a login and password.</summary>
    public async Task<SessionState> SignInAsync(string login, string password)
        => await screen.Client.Session.SignInAsync(new SessionSignInRequest { Mode = AuthMode.Password, Login = login, Password = password });

    /// <summary>Signs in with a scanned employee badge.</summary>
    public async Task<SessionState> SignInWithBadgeAsync(string badgeCode)
        => await screen.Client.Session.SignInAsync(new SessionSignInRequest { Mode = AuthMode.Barcode, Barcode = badgeCode });
}
