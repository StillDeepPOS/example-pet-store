using Avalonia.Controls;
using Avalonia.Interactivity;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Cashier sign-in: their name in the list and their password (the last employee signed in on the post is already
/// selected), or their sealed badge, which signs them in without a password. Everything goes through the contract:
/// employee list, store name, the post's link and startup, sign-in.
/// </summary>
[PublicPage]
public partial class LoginView : PosView
{
    /// <summary>Last employee signed in on this post since its startup: the next shift finds them selected.</summary>
    private static string? s_lastLogin;

    private IReadOnlyList<UserSummary> _users = [];
    private bool _usersLoaded;
    private bool _busy;

    /// <summary>Every call this screen makes to the POS core (LoginView.Core.cs).</summary>
    private readonly LoginCore _core;
    private readonly PostDesign _design;

    public LoginView(PosContext context) : base(context)
    {
        _core = new LoginCore(context.Screen);
        InitializeComponent();
        _design = context.Design;
        Card.Subtitle = _design.LogoSaysName ? L("Connexion", "Sign in") : _design.Title(Lang);
        UserLabel.Text = L("Employé (ou passez votre badge)", "Employee (or swipe your badge)");
        PasswordLabel.Text = L("Mot de passe", "Password");
        SignInButton.Content = L("Se connecter", "Sign in");
        RetryButton.Content = L("Réessayer", "Try again");
        OfflineText.Text = L("Hors ligne : le serveur du commerce ne répond pas. Seul un employé déjà connecté en ligne sur ce poste peut entrer, avec les droits de sa dernière connexion.",
            "Offline: the store server is not responding. Only an employee who already signed in online on this register can enter, with the rights of their last sign-in.");

        ListenContract(OnRegisterChangedAsync, Event.PayloadOneofCase.RegisterLinkChanged, Event.PayloadOneofCase.RegisterStartupChanged);
        Keep(Screen.Events.OnResumed(OnResumedAsync));
        // Sealed badge only, whatever the source: a serial reader does not go through this screen.
        Keep(Screen.ExpectBadges(OnEmployeeScannedAsync, refused =>
        {
            ShowMessage(refused, error: true);
            return Task.CompletedTask;
        }));
        Render();
    }

    public override async Task ShownAsync()
    {
        if (Screen.Sync.Startup?.NeedsServer == true) return;
        Password.Focus();
        await LoadUsersAsync();
        await LoadStoreNameAsync();
    }

    /// <summary>The form, or waiting for the server when the local database is damaged.</summary>
    private void Render()
    {
        Card.Title = CardTitle(Screen.StoreName);
        bool damaged = Screen.Sync.Startup?.NeedsServer == true;
        DamagedPanel.IsVisible = damaged;
        FormPanel.IsVisible = !damaged;
        DamagedText.Text = Screen.Sync.Startup?.ProblemMessage;
        OfflineBanner.IsVisible = !Screen.ServerConnected;
    }

    /// <summary>
    /// Startup changed: the server came back after a damaged database, the form comes back. Link back: the post often starts
    /// before its session is open, the list follows.
    /// </summary>
    private async Task OnRegisterChangedAsync(Event received)
    {
        Render();
        if (received.PayloadCase == Event.PayloadOneofCase.RegisterStartupChanged)
        {
            if (Screen.Sync.Startup?.NeedsServer == true) return;
            RetryBanner.IsVisible = false;
            MessageBanner.IsVisible = false;
            await LoadUsersAsync();
            await LoadStoreNameAsync();
            return;
        }
        if (!Screen.ServerConnected) return;
        if (!_usersLoaded) await LoadUsersAsync();
        await LoadStoreNameAsync();
    }

    /// <summary>Stream reconnected: a startup repaired during the cut may have passed without its event.</summary>
    private async Task OnResumedAsync()
    {
        if (Screen.Sync.Startup?.NeedsServer != true) return;
        try
        {
            await Screen.RefreshSyncAsync();
        }
        catch (RpcException)
        {
            return;
        }
        Render();
        if (Screen.Sync.Startup?.NeedsServer == true) return;
        await LoadUsersAsync();
        await LoadStoreNameAsync();
    }

    /// <summary>Only gesture offered while the server does not come back: restart the connection and wait a bit.</summary>
    private async void OnRetry(object? sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        RetryButton.IsEnabled = false;
        RetryButton.Content = L("Connexion au serveur…", "Connecting to the server…");
        RetryBanner.IsVisible = false;
        bool stillWaiting;
        try
        {
            stillWaiting = (await Screen.RetryStartupAsync()).Startup?.NeedsServer == true;
        }
        catch (RpcException)
        {
            stillWaiting = true;
        }
        finally
        {
            _busy = false;
            RetryButton.IsEnabled = true;
            RetryButton.Content = L("Réessayer", "Try again");
        }
        RetryText.Text = L("Le serveur ne répond toujours pas. Vérifiez le réseau, puis réessayez.", "The server still does not respond. Check the network, then try again.");
        RetryBanner.IsVisible = stillWaiting;
        Render();
    }

    private async Task LoadUsersAsync()
    {
        try
        {
            _users = await _core.UsersAsync();
            MessageBanner.IsVisible = false;
            _usersLoaded = _users.Count > 0;
            Users.ItemsSource = _users.Select(u => u.DisplayName).ToList();
            if (_users.Count == 0 && !Screen.ServerConnected)
            {
                ShowMessage(L("Serveur injoignable : aucun employé ne s'est encore connecté en ligne sur ce poste.",
                    "Server unreachable: no employee has signed in online on this register yet."), error: true);
                return;
            }
            if (_users.Count == 0)
            {
                // Without employees, the screen would stay silent and the cashier would not know why.
                ShowMessage(L("Aucun employé n'est rattaché à ce poste. Vérifiez que le serveur pointe sur la bonne base et que le poste y est configuré.",
                    "No employee is assigned to this register. Check that the server points to the right database and that the register is set up there."), error: true);
                return;
            }
            int last = _users.ToList().FindIndex(u => u.Login == s_lastLogin);
            Users.SelectedIndex = Math.Max(last, 0);
            // The same employee as last time does not trigger a selection change: the demo password is set here too.
            FillDemoPassword();
            if (Screen.Local.DemoMode)
            {
                // Demo post: the password is the same for every employee, and the screen shows it.
                DemoText.Text = Screen.Local.DemoPassword is { Length: > 0 } password
                    ? L($"Poste de démonstration : mot de passe {password}", $"Demo register: password {password}")
                    : L("Poste de démonstration.", "Demo register.");
                DemoBanner.IsVisible = true;
            }
        }
        catch (RpcException ex)
        {
            if (Screen.ServerConnected) ShowMessage(L("Liste des employés indisponible : ", "Employee list unavailable: ") + Screen.Explain(ex), error: true);
            else ShowMessage(L("Connexion au serveur du commerce en cours…", "Connecting to the store server…"), error: false);
        }
    }

    private string CardTitle(string store) => _design.LogoSaysName ? _design.Title(Lang) : store;

    private async Task LoadStoreNameAsync()
    {
        try
        {
            Card.Title = CardTitle(await Screen.RefreshStoreNameAsync());
        }
        catch (RpcException)
        {
            // Server unreachable: the name comes back at the next connection.
        }
    }

    /// <summary>Choosing an employee puts the cursor in the password (filled in demo).</summary>
    private void OnUserChosen(object? sender, SelectionChangedEventArgs e)
    {
        MessageBanner.IsVisible = false;
        FillDemoPassword();
    }

    private void FillDemoPassword()
    {
        Password.Text = Screen.Local.DemoMode ? Screen.Local.DemoPassword : string.Empty;
        Password.Focus();
    }

    /// <summary>The company's sealed badge: the post checks it and signs its employee in, without a password.</summary>
    private async Task OnEmployeeScannedAsync(ScanResult badge)
    {
        if (SessionRights.SignedIn(Screen.State)) return;
        MessageBanner.IsVisible = false;
        try
        {
            SessionState signedIn = await _core.SignInWithBadgeAsync(badge.Code);
            if (signedIn.User?.Login is { Length: > 0 } login) s_lastLogin = login;
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
        }
    }

    private async void OnSignIn(object? sender, RoutedEventArgs e)
    {
        MessageBanner.IsVisible = false;
        if (Users.SelectedIndex < 0 || Users.SelectedIndex >= _users.Count)
        {
            ShowMessage(L("Choisissez votre nom, ou passez votre badge.", "Choose your name, or swipe your badge."), error: true);
            return;
        }
        if (_busy) return;
        _busy = true;
        SignInButton.IsEnabled = false;
        try
        {
            string login = _users[Users.SelectedIndex].Login;
            await _core.SignInAsync(login, Password.Text ?? string.Empty);
            s_lastLogin = login;
            Password.Text = string.Empty;
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
            Password.Text = string.Empty;
            Password.Focus();
        }
        finally
        {
            _busy = false;
            SignInButton.IsEnabled = true;
        }
    }

    private void ShowMessage(string message, bool error)
    {
        MessageText.Text = message;
        MessageBanner.Classes.Set("muted", !error);
        MessageBanner.IsVisible = true;
    }
}
