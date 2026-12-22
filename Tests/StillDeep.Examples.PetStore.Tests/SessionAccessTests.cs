using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Screen permissions of the posts read from the contract's session (<see cref="SessionAccess"/>): the rule declared by the view
/// (<c>RequiresPermission</c>, <c>OthersPermission</c>) judged like the posts and the Admin, without the facade.
/// </summary>
public sealed class SessionAccessTests
{
    private static SessionState Employee(params string[] permissions)
        => new()
        {
            User = new UserSummary { UserId = "12", Login = "marie", DisplayName = "Marie" },
            Permissions = { permissions },
        };

    /// <summary>Closing one's own shift needs shift.close; a colleague's also needs shift.force_close.</summary>
    [Fact]
    public void Closing_a_coworker_shift_needs_the_force_permission()
    {
        SessionState cashier = Employee("shift.close");
        Assert.True(SessionAccess.CanView(cashier, typeof(ShiftCloseDialog), "12"));
        Assert.False(SessionAccess.CanView(cashier, typeof(ShiftCloseDialog), "13"));

        SessionState manager = Employee("shift.close", "shift.force_close");
        Assert.True(SessionAccess.CanView(manager, typeof(ShiftCloseDialog), "13"));
        Assert.True(SessionAccess.CanView(Employee(SessionRightsUniversal), typeof(ShiftCloseDialog), "13"));
        Assert.False(SessionAccess.CanView(Employee("sales.refund"), typeof(ShiftCloseDialog), "12"));
    }

    /// <summary>Without a signed-in employee (or for a service session), no screen of the post opens.</summary>
    [Fact]
    public void Nobody_signed_in_sees_no_register_screen()
    {
        Assert.False(SessionAccess.CanView(null, typeof(ShiftPickerDialog)));
        Assert.False(SessionAccess.CanView(new SessionState(), typeof(ShiftPickerDialog)));
        SessionState service = Employee("*");
        service.ServiceSession = true;
        Assert.False(SessionAccess.CanView(service, typeof(ShiftPickerDialog)));
        Assert.True(SessionAccess.CanView(Employee("shift.close"), typeof(ShiftPickerDialog)));
    }

    /// <summary>A view that declares no rule stays closed, never open by default.</summary>
    [Fact]
    public void An_undeclared_view_stays_closed()
        => Assert.False(SessionAccess.CanView(Employee("*"), typeof(UndeclaredView)));

    /// <summary>The post's sign-in screen is public: it opens before any employee is signed in.</summary>
    [Fact]
    public void The_login_screen_opens_before_anyone_signs_in()
        => Assert.True(SessionAccess.CanView(null, typeof(LoginView)));

    /// <summary>View without <c>[PublicPage]</c>, <c>[SignedInPage]</c> or <c>[RequiresPermission]</c>.</summary>
    private sealed class UndeclaredView;

    private const string SessionRightsUniversal = StillDeep.Intelligence.Client.SessionRights.Universal;
}
