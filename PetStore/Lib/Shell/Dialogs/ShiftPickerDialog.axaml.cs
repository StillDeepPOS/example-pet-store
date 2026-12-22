using Avalonia.Controls;
using Avalonia.Interactivity;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Open or paused shifts the signed-in employee can close here: their own left on another post, or the team's for a
/// manager (shift.force_close). The server decides the list (<c>ShiftService.ListShifts</c>, unfinished). A choice opens
/// <see cref="ShiftCloseDialog"/> on that shift.
/// </summary>
[RequiresPermission("shift.close")]
public partial class ShiftPickerDialog : PosDialog
{
    /// <summary>Every call this dialog makes to the POS core (ShiftPickerDialog.Core.cs).</summary>
    private readonly ShiftPickerCore _core;

    private ShiftPickerDialog(PosContext context) : base(context)
    {
        _core = new ShiftPickerCore(context.Screen);
        InitializeComponent();
        Title = L("Quarts à fermer", "Shifts to close");
        CloseButton.Content = L("Fermer", "Close");
    }

    public static async Task ShowAsync(PosContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ShiftPickerDialog dialog = new(context);
        await dialog.LoadAsync();
        await context.ShowDialogAsync<bool>(dialog);
    }

    private async Task LoadAsync()
    {
        Shifts.Children.Clear();
        MessageText.IsVisible = false;
        IReadOnlyList<Shift> shifts;
        try
        {
            shifts = await _core.UnfinishedShiftsAsync();
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex));
            return;
        }
        if (shifts.Count == 0) ShowMessage(L("Aucun quart ouvert ni en pause.", "No open or paused shifts."));
        foreach (Shift shift in shifts)
        {
            Button pick = new() { Content = Label(shift), Classes = { "block" }, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            pick.Click += async (_, _) =>
            {
                await ShiftCloseDialog.ShowAsync(Context, shift.ShiftId);
                await LoadAsync();
            };
            Shifts.Children.Add(pick);
        }
    }

    private string Label(Shift shift)
        => $"{shift.UserDisplayName} - {shift.PostName} - {(shift.Status == ShiftStatus.Paused ? L("en pause", "paused") : L("ouvert", "open"))} {L("depuis", "since")} {Screen.Format.DateTimeLabel(shift.OpenedAt)}";

    private void ShowMessage(string message)
    {
        MessageText.Text = message;
        MessageText.IsVisible = true;
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
