using SimplePetStore.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>
/// Opening the shift: the employee declares the cash in the drawer (the register proposes the last amount declared on this
/// post). When their shift is still open on another post, they resume it here instead (when it is paused).
/// </summary>
[SignedInPage]
public sealed class OpenShiftPanel : UserControl
{
    private readonly StillDeepPost _post;
    private readonly TextBox _cash = new() { Width = 120 };

    public OpenShiftPanel(StillDeepPost post)
    {
        _post = post;
        ElsewhereId = post.Shift.Elsewhere?.ShiftId;
        ResumableHere = post.Shift.CanResumeHere;
        TableLayoutPanel form = new() { ColumnCount = 1, AutoSize = true, Padding = new Padding(20) };
        if (post.Shift.Elsewhere is { } elsewhere)
        {
            form.Controls.Add(new Label
            {
                AutoSize = true,
                Text = post.Shift.CanResumeHere
                    ? Lang.T($"Votre quart est en pause sur {elsewhere.PostName}.", $"Your shift is paused on {elsewhere.PostName}.")
                    : Lang.T($"Votre quart est ouvert sur {elsewhere.PostName} : mettez-le en pause là-bas pour le reprendre ici.",
                        $"Your shift is open on {elsewhere.PostName}: pause it there to resume it here."),
            });
            if (post.Shift.CanResumeHere) form.Controls.Add(Ui.Button(Lang.T("Reprendre ici", "Resume here"), OnResumeHere));
        }
        else
        {
            form.Controls.Add(new Label { Text = Lang.T("Fonds de caisse", "Opening float"), AutoSize = true });
            form.Controls.Add(_cash);
            form.Controls.Add(Ui.Button(Lang.T("Ouvrir le quart", "Open the shift"), OnOpen));
            _cash.Text = ScreenFormat.ToDecimal(post.Shift.SuggestedOpeningCash.Cents).ToString("0.00", Lang.Culture);
        }
        form.Controls.Add(Ui.Button(Lang.T("Changer d'employé", "Switch employee"), OnSwitch));
        Controls.Add(form);
    }

    /// <summary>The shift open elsewhere when this panel was built: when the session says otherwise, the window rebuilds it.</summary>
    public string? ElsewhereId { get; }

    /// <summary>Whether that shift could be resumed here when this panel was built (it changes when the other post pauses it).</summary>
    public bool ResumableHere { get; }

    /// <summary>The amount is read as the register reads it; a wrong amount never opens the shift at 0.</summary>
    private async void OnOpen(object? sender, EventArgs e)
    {
        if (!_post.Format.TryParseNumber(_cash.Text, out decimal amount) || amount < 0)
        {
            Ui.Error(Lang.T($"« {_cash.Text} » n'est pas un montant valide.", $"\"{_cash.Text}\" is not a valid amount."));
            return;
        }
        await Ui.RunAsync(_post, sender as Control, () => _post.Shift.OpenAsync(new Money { Cents = ScreenFormat.ToCents(amount) }));
    }

    private async void OnResumeHere(object? sender, EventArgs e)
    {
        if (_post.Shift.Elsewhere is { } shift) await Ui.RunAsync(_post, sender as Control, () => _post.Shift.ResumeHereAsync(shift.ShiftId));
    }

    private async void OnSwitch(object? sender, EventArgs e) => await Ui.RunAsync(_post, sender as Control, _post.Employees.SignOutAsync);
}
