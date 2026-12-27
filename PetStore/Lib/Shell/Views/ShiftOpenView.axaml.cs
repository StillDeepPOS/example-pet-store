using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Shift opening: the employee declares the drawer's money, offered at the last float declared on this post. Their shift
/// left on another post: paused, they resume it here; otherwise they count it and close it from here. Session and shift go
/// through the contract.
/// </summary>
[SignedInPage]
public partial class ShiftOpenView : PosView
{
    private bool _busy;

    /// <summary>The opening's key, kept from one try to the next: a lost answer does not make a second shift.</summary>
    private string _openingKey = NewKey();

    /// <summary>Every call this screen makes to the POS core (ShiftOpenView.Core.cs).</summary>
    private readonly ShiftOpenCore _core;

    public ShiftOpenView(PosContext context) : base(context)
    {
        _core = new ShiftOpenCore(context.Screen);
        InitializeComponent();
        Card.Title = L("Ouvrir le quart", "Open the shift");
        FloatLabel.Text = L("Fonds de caisse", "Opening float");
        FloatHint.Text = L("Argent présent dans le tiroir au départ. La fermeture comparera ce montant au compte.",
            "Cash in the drawer at the start. Closing will compare this amount with the count.");
        OpenButton.Content = L("Ouvrir le quart", "Open the shift");
        ResumeButton.Content = L("Reprendre ici", "Resume here");
        CloseElsewhereButton.Content = L("Compter et fermer ici", "Count and close here");
        ShiftsButton.Content = L("Quarts à fermer", "Shifts to close");
        SwitchButton.Content = L("Changer d'employé", "Switch employee");
        OfflineText.Text = L("Hors ligne : le quart s'ouvre sans le serveur, sous un numéro QT de ce poste ; il partira au serveur avec ses ventes à son retour.",
            "Offline: the shift opens without the server, under a QT number from this register; it will go to the server with its sales when the server is back.");
        Float.Text = ScreenFormat.ToDecimal(Screen.State.SuggestedOpeningCash?.Cents ?? 0).ToString("0.00", Screen.Format.Culture);
        // The offered amount is replaced with one keystroke: the field is fully selected as soon as it takes focus. With a click,
        // the selection waits for the release, otherwise the click puts the cursor back in place.
        bool selectOnRelease = false;
        Float.GotFocus += (_, e) =>
        {
            if (e.NavigationMethod == NavigationMethod.Pointer) selectOnRelease = true;
            else Float.SelectAll();
        };
        Float.AddHandler(PointerReleasedEvent, (_, _) =>
        {
            if (!selectOnRelease) return;
            selectOnRelease = false;
            Float.SelectAll();
        }, RoutingStrategies.Bubble, handledEventsToo: true);

        // The post's link (offline banner) and shift left elsewhere (read again, resumed, closed): the screen redraws.
        ListenContract(_ => Rendered(), Event.PayloadOneofCase.RegisterLinkChanged);
        ListenSession(_ => Rendered());
        // Sealed badge only, whatever the source: a serial reader does not go through this screen.
        Keep(Screen.ExpectBadges(OnEmployeeScannedAsync, refused =>
        {
            ShowError(refused);
            return Task.CompletedTask;
        }));
        Render();
    }

    public override Task ShownAsync()
    {
        // The screen was just set: focus waits until it is in the window.
        Dispatcher.UIThread.Post(() => Float.Focus(), DispatcherPriority.Loaded);
        return Task.CompletedTask;
    }

    private static string NewKey() => ContractIds.Text(Guid.CreateVersion7());

    private Task Rendered()
    {
        Render();
        return Task.CompletedTask;
    }

    /// <summary>Shift to resume: one single path, without a float to declare or a greyed-out button.</summary>
    private void Render()
    {
        Card.Subtitle = Screen.State.User?.DisplayName;
        Shift? elsewhere = Screen.State.ShiftElsewhere;
        ElsewhereBanner.IsVisible = elsewhere is not null;
        if (elsewhere is not null) ElsewhereText.Text = Elsewhere(elsewhere);
        ResumeButton.IsVisible = Screen.State.CanResumeHere;
        FloatPanel.IsVisible = elsewhere is null;
        OpenButton.IsVisible = elsewhere is null;
        OfflineBanner.IsVisible = !Screen.ServerConnected;
        ShiftsButton.IsVisible = Screen.Can("shift.force_close");
    }

    private string Elsewhere(Shift shift) => Screen.State.CanResumeHere
        ? L($"Votre quart est en pause sur {shift.PostName} depuis {Screen.Format.DateTimeLabel(shift.PausedAt)}. Reprenez-le ici : vos ventes restent sur le même quart.",
            $"Your shift is paused on {shift.PostName} since {Screen.Format.DateTimeLabel(shift.PausedAt)}. Resume it here: your sales stay on the same shift.")
        : L($"Votre quart est ouvert sur {shift.PostName}. Mettez-le en pause là-bas pour le reprendre ici, ou comptez-le et fermez-le d'ici.",
            $"Your shift is open on {shift.PostName}. Pause it there to resume it here, or count it and close it from here.");

    /// <summary>The badge opens its employee's shift with this float.</summary>
    private async Task OnEmployeeScannedAsync(ScanResult badge)
    {
        if (Screen.State.Shift is not null) return;
        await OpenAsync(cash => _core.OpenWithBadgeAsync(badge.Code, cash, _openingKey));
    }

    private async void OnOpen(object? sender, RoutedEventArgs e)
        => await OpenAsync(cash => _core.OpenAsync(Screen.State.User?.UserId ?? string.Empty, cash, _openingKey));

    private async Task OpenAsync(Func<Money, Task> open)
    {
        ErrorBanner.IsVisible = false;
        string typed = Float.Text ?? string.Empty;
        // A mistyped float never opens the shift at $0: the close would count a false variance.
        if (!Screen.Format.TryParseNumber(typed, out decimal openingCash) || openingCash < 0)
        {
            ShowError(L($"Fonds de caisse : « {typed} » n'est pas un montant valide.", $"Opening float: \"{typed}\" is not a valid amount."));
            Float.Focus();
            return;
        }
        if (_busy) return;
        _busy = true;
        OpenButton.IsEnabled = false;
        try
        {
            await open(new Money { Cents = ScreenFormat.ToCents(openingCash) });
        }
        catch (RpcException ex)
        {
            // Refused, nothing opened: the next try is another opening. Link cut: the same one, maybe done.
            if (!Refusal.Of(ex).LinkDown) _openingKey = NewKey();
            ShowError(Screen.Explain(ex));
        }
        finally
        {
            _busy = false;
            OpenButton.IsEnabled = true;
        }
    }

    /// <summary>The shift paused on another post moves here, its sales with it.</summary>
    private async void OnResumeHere(object? sender, RoutedEventArgs e)
    {
        if (Screen.State.ShiftElsewhere is not { } shift || _busy) return;
        ErrorBanner.IsVisible = false;
        _busy = true;
        ResumeButton.IsEnabled = false;
        try
        {
            await _core.ResumeAsync(shift.ShiftId);
        }
        catch (RpcException ex)
        {
            ShowError(Screen.Explain(ex));
        }
        finally
        {
            _busy = false;
            ResumeButton.IsEnabled = true;
        }
    }

    private async void OnCloseElsewhere(object? sender, RoutedEventArgs e)
    {
        if (Screen.State.ShiftElsewhere is not { } shift) return;
        await ShiftCloseDialog.ShowAsync(Context, other: shift.ShiftId);
        ErrorBanner.IsVisible = false;
        await ReadElsewhereAsync();
    }

    /// <summary>A shift closed from here changes what the opening refused: the earlier refusal no longer holds.</summary>
    private async void OnShifts(object? sender, RoutedEventArgs e)
    {
        await ShiftPickerDialog.ShowAsync(Context);
        ErrorBanner.IsVisible = false;
        await ReadElsewhereAsync();
    }

    /// <summary>A shift closed from here is no longer elsewhere: the post reads the employee's shift again before showing it.</summary>
    private async Task ReadElsewhereAsync()
    {
        try
        {
            await _core.RefreshShiftElsewhereAsync();
        }
        catch (RpcException ex)
        {
            ShowError(Screen.Explain(ex));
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
