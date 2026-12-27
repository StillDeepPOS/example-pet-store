using Avalonia.Controls;
using Avalonia.Interactivity;

namespace StillDeep.Examples.PetStore.Shell.Ui;

/// <summary>
/// Shared footer of the dialogs (<see cref="Dialogs.PosDialog"/>): the error, Cancel (Esc) and the confirming button
/// (Enter). The dialog gives the labels and listens to <see cref="Confirmed"/> and <see cref="Cancelled"/>.
/// </summary>
public partial class DialogFooter : UserControl
{
    public DialogFooter()
    {
        InitializeComponent();
    }

    public event EventHandler? Confirmed;

    public event EventHandler? Cancelled;

    public string ConfirmText
    {
        get => ConfirmButton.Content as string ?? string.Empty;
        set => ConfirmButton.Content = value;
    }

    public string CancelText
    {
        get => CancelButton.Content as string ?? string.Empty;
        set => CancelButton.Content = value;
    }

    /// <summary>The error told in the footer; empty, nothing is told.</summary>
    public string Error
    {
        get => ErrorText.Text ?? string.Empty;
        set => ErrorText.Text = value;
    }

    /// <summary>Server call in progress: the confirmation stays greyed out.</summary>
    public bool Busy
    {
        get => !ConfirmButton.IsEnabled;
        set => ConfirmButton.IsEnabled = !value;
    }

    private void OnConfirm(object? sender, RoutedEventArgs e) => Confirmed?.Invoke(this, EventArgs.Empty);

    private void OnCancel(object? sender, RoutedEventArgs e) => Cancelled?.Invoke(this, EventArgs.Empty);
}
