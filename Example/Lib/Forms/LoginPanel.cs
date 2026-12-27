using SimplePetStore.Core;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>Sign in: the employee picks their name and types their password. The register checks it.</summary>
[PublicPage]
public sealed class LoginPanel : UserControl
{
    private readonly StillDeepPost _post;
    private readonly ComboBox _employees = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly TextBox _password = new() { UseSystemPasswordChar = true, Width = 260 };
    private readonly Button _signIn;

    public LoginPanel(StillDeepPost post)
    {
        _post = post;
        _signIn = Ui.Button(Lang.T("Se connecter", "Sign in"), OnSignIn);
        TableLayoutPanel form = new() { ColumnCount = 1, AutoSize = true, Padding = new Padding(20) };
        form.Controls.Add(new Label { Text = Lang.T("Employé", "Employee"), AutoSize = true });
        form.Controls.Add(_employees);
        form.Controls.Add(new Label { Text = Lang.T("Mot de passe", "Password"), AutoSize = true });
        form.Controls.Add(_password);
        form.Controls.Add(_signIn);
        if (post.Employees.DemoPassword is { Length: > 0 } demo)
        {
            form.Controls.Add(new Label { Text = Lang.T($"Poste de démonstration : mot de passe {demo}", $"Demo register: password {demo}"), AutoSize = true });
        }
        Controls.Add(form);
        _password.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) OnSignIn(_signIn, e);
        };
    }

    /// <summary>The employees of this post, read when the panel appears; a demo post fills the password.</summary>
    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<UserSummary> users = await _post.Employees.ListAsync();
            _employees.DisplayMember = nameof(UserSummary.DisplayName);
            _employees.DataSource = users.ToList();
            if (users.Count == 0) Ui.Info(Lang.T("Aucun employé n'est rattaché à ce poste.", "No employee is assigned to this register."));
        });
        _password.Text = _post.Employees.DemoPassword;
        _password.Focus();
    }

    /// <summary>Signed in, the session changes and the window moves on by itself.</summary>
    private async void OnSignIn(object? sender, EventArgs e)
    {
        if (_employees.SelectedItem is not UserSummary user) return;
        bool done = await Ui.RunAsync(_post, _signIn, () => _post.Employees.SignInAsync(user.Login, _password.Text));
        if (!done) _password.Text = string.Empty;
    }
}
