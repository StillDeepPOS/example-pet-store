using SimplePetStore.Core;
using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>The shift is paused: the post is locked until the employee types their password again.</summary>
[SignedInPage]
public sealed class PausedPanel : UserControl
{
    private readonly StillDeepPost _post;
    private readonly TextBox _password = new() { UseSystemPasswordChar = true, Width = 260 };

    public PausedPanel(StillDeepPost post)
    {
        _post = post;
        TableLayoutPanel form = new() { ColumnCount = 1, AutoSize = true, Padding = new Padding(20) };
        form.Controls.Add(new Label { Text = Lang.T($"En pause : {post.Session.User?.DisplayName}", $"Paused: {post.Session.User?.DisplayName}"), AutoSize = true });
        form.Controls.Add(new Label { Text = Lang.T("Mot de passe", "Password"), AutoSize = true });
        form.Controls.Add(_password);
        form.Controls.Add(Ui.Button(Lang.T("Reprendre", "Resume"), OnResume));
        form.Controls.Add(Ui.Button(Lang.T("Changer d'employé", "Switch employee"), OnSwitch));
        Controls.Add(form);
        _password.Text = post.Employees.DemoPassword;
    }

    private async void OnResume(object? sender, EventArgs e)
    {
        if (!await Ui.RunAsync(_post, sender as Control, () => _post.Shift.ResumeAsync(_password.Text))) _password.Text = string.Empty;
    }

    private async void OnSwitch(object? sender, EventArgs e) => await Ui.RunAsync(_post, sender as Control, _post.Employees.SignOutAsync);
}
