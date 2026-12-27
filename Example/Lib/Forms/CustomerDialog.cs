using SimplePetStore.Core;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>Finds a customer by name, phone or email (the register searches).</summary>
[RequiresPermission("member.search")]
public sealed class CustomerDialog : Form
{
    private readonly StillDeepPost _post;
    private readonly TextBox _search = new() { Width = 260 };
    private readonly ListView _found = Ui.List((Lang.T("Nom", "Name"), 220), (Lang.T("Téléphone", "Phone"), 120), (Lang.T("Courriel", "Email"), 200));

    private CustomerDialog(StillDeepPost post)
    {
        _post = post;
        Text = Lang.T("Choisir un client", "Choose a customer");
        Width = 600;
        Height = 420;
        StartPosition = FormStartPosition.CenterParent;
        Button search = Ui.Button(Lang.T("Chercher", "Search"), OnSearch);
        Button choose = Ui.Button(Lang.T("Choisir", "Choose"), (_, _) => Choose());
        Button cancel = new() { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        AcceptButton = search;
        CancelButton = cancel;
        _found.DoubleClick += (_, _) => Choose();
        FlowLayoutPanel buttons = Ui.Row(choose, cancel);
        buttons.Dock = DockStyle.Bottom;
        Controls.Add(_found);
        Controls.Add(Ui.Row(_search, search));
        Controls.Add(buttons);
    }

    public Member? Chosen { get; private set; }

    /// <summary>The customer chosen, or null.</summary>
    public static Member? Choose(IWin32Window? owner, StillDeepPost post)
    {
        using CustomerDialog dialog = new(post);
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Chosen : null;
    }

    private async void OnSearch(object? sender, EventArgs e)
        => await Ui.RunAsync(_post, sender as Control, async () =>
        {
            IReadOnlyList<Member> members = await _post.Customers.SearchAsync(_search.Text.Trim());
            _found.Items.Clear();
            foreach (Member member in members) _found.Items.Add(new ListViewItem([member.DisplayName, member.Phone, member.Email]) { Tag = member });
        });

    private void Choose()
    {
        if (Ui.Selected<Member>(_found) is not { } member) return;
        Chosen = member;
        DialogResult = DialogResult.OK;
    }
}
