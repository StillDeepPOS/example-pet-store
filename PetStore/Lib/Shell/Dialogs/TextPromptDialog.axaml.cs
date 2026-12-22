using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>Entering a line of text; the result is the text, or null if the dialog is closed without saving.</summary>
[PublicPage]
public partial class TextPromptDialog : PosDialog
{
    public TextPromptDialog(PosContext context, string title, string initial) : base(context)
    {
        InitializeComponent();
        Title = title;
        Value.Text = initial;
        FirstField = Value;
        SetFooter(L("Enregistrer", "Save"), () =>
        {
            Close(Value.Text ?? string.Empty);
            return Task.CompletedTask;
        });
    }
}
