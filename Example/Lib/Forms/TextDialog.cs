using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>A small box that asks for one value (a quantity, an amount).</summary>
[SignedInPage]
public sealed class TextDialog : Form
{
    private readonly TextBox _value = new() { Width = 200 };

    private TextDialog(string question, string value)
    {
        Text = question;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimizeBox = MaximizeBox = false;
        _value.Text = value;
        Button ok = new() { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
        Button cancel = new() { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        AcceptButton = ok;
        CancelButton = cancel;
        FlowLayoutPanel content = new() { AutoSize = true, Padding = new Padding(12) };
        content.Controls.AddRange([new Label { Text = question, AutoSize = true }, _value, ok, cancel]);
        Controls.Add(content);
    }

    /// <summary>The text typed, or null when cancelled.</summary>
    public static string? Ask(IWin32Window? owner, string question, string value)
    {
        using TextDialog dialog = new(question, value);
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog._value.Text : null;
    }
}
