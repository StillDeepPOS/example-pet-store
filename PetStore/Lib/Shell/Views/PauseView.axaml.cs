using Avalonia.Interactivity;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Register locked during the shift's pause: the employee resumes with their badge or password, which the post checks again
/// (<c>ShiftService.ResumeShift</c>); a colleague can sign in instead (the shift stays paused).
/// </summary>
[SignedInPage]
public partial class PauseView : PosView
{
    private bool _busy;

    /// <summary>Every call this screen makes to the POS core (PauseView.Core.cs).</summary>
    private readonly PauseCore _core;

    public PauseView(PosContext context) : base(context)
    {
        _core = new PauseCore(context.Screen);
        InitializeComponent();
        Card.Title = context.Design.LogoSaysName ? context.Design.Title(Lang) : Screen.StoreName;
        Card.Subtitle = L("Quart en pause", "Shift paused");
        string since = Screen.State.Shift?.PausedAt is { } paused
            ? L($", depuis {Screen.Format.TimeLabel(paused)}", $", since {Screen.Format.TimeLabel(paused)}")
            : string.Empty;
        Who.Text = (Screen.State.User?.DisplayName ?? string.Empty) + since;
        Hint.Text = L("Passez votre badge, ou tapez votre mot de passe, pour reprendre la caisse.", "Swipe your badge, or type your password, to resume the register.");
        PasswordLabel.Text = L("Mot de passe", "Password");
        ResumeButton.Content = L("Reprendre le quart", "Resume the shift");
        SwitchButton.Content = L("Changer d'employé (le quart reste en pause)", "Switch employee (the shift stays paused)");
        if (Screen.Local.DemoMode) Password.Text = Screen.Local.DemoPassword;

        // Sealed badge only: an item scanned during the pause does not reach the cart.
        Keep(Screen.ExpectBadges(
            badge => ResumeAsync(shiftId => _core.ResumeWithBadgeAsync(shiftId, badge.Code)),
            refused =>
            {
                ShowError(refused);
                return Task.CompletedTask;
            }));
    }

    public override Task ShownAsync()
    {
        Password.Focus();
        return Task.CompletedTask;
    }

    private async void OnResume(object? sender, RoutedEventArgs e)
        => await ResumeAsync(shiftId => _core.ResumeAsync(shiftId, Password.Text ?? string.Empty));

    private async Task ResumeAsync(Func<string, Task> resume)
    {
        if (_busy || Screen.State.Shift is not { } shift) return;
        _busy = true;
        ResumeButton.IsEnabled = false;
        ErrorBanner.IsVisible = false;
        try
        {
            await resume(shift.ShiftId);
            Password.Text = string.Empty;
        }
        catch (RpcException ex)
        {
            ShowError(Screen.Explain(ex));
            Password.Text = string.Empty;
            Password.Focus();
        }
        finally
        {
            _busy = false;
            ResumeButton.IsEnabled = true;
        }
    }

    private async void OnSwitchEmployee(object? sender, RoutedEventArgs e)
    {
        try
        {
            await _core.SignOutAsync();
        }
        catch (RpcException ex)
        {
            ShowError(Screen.Explain(ex));
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorBanner.IsVisible = true;
    }
}
