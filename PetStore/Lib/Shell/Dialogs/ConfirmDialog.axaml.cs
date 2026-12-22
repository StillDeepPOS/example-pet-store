using Avalonia.Interactivity;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>Yes or no to a gesture that cancels or destroys; the result is true only on confirmation.</summary>
[PublicPage]
public partial class ConfirmDialog : PosDialog
{
    /// <param name="cancelText">Null: Back, in the post's language; empty: a plain notice, without a second button.</param>
    /// <param name="danger">Destructive gesture: the confirmation as a danger outline, never filled.</param>
    public ConfirmDialog(PosContext context, string title, string message, string confirmText, string? cancelText = null, bool danger = false)
        : base(context)
    {
        InitializeComponent();
        Title = title;
        Message.Text = message;
        ConfirmButton.Content = confirmText;
        CancelButton.Content = cancelText ?? L("Retour", "Back");
        CancelButton.IsVisible = cancelText is not { Length: 0 };
        if (danger)
        {
            ConfirmButton.Classes.Remove("primary");
            ConfirmButton.Classes.Add("danger");
        }
    }

    private void OnConfirm(object? sender, RoutedEventArgs e) => Close(true);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
