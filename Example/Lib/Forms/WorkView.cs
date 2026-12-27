using SimplePetStore.Core;
using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>A tab of a register: its title, its view (which declares who may open it) and how to build it.</summary>
public sealed record WorkTab(string Title, Type View, Func<Control> Create)
{
    public static WorkTab Of<TView>(string title, Func<TView> create) where TView : Control => new(title, typeof(TView), create);
}

/// <summary>
/// The work screen of a register: the tabs its employee may open, and the cart on the right, shared by all of them. A tab they
/// may not open is not built: it reads nothing.
/// </summary>
[SignedInPage]
public sealed class WorkView : UserControl
{
    public WorkView(StillDeepPost post, params WorkTab[] tabs)
    {
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(tabs);
        TabControl pages = new() { Dock = DockStyle.Fill };
        foreach (WorkTab tab in tabs.Where(t => post.Employees.CanView(t.View)))
        {
            TabPage page = new(tab.Title);
            Control content = tab.Create();
            content.Dock = DockStyle.Fill;
            page.Controls.Add(content);
            pages.TabPages.Add(page);
        }
        if (pages.TabPages.Count > 0)
        {
            Controls.Add(pages);
        }
        else
        {
            Controls.Add(new Label { Text = Lang.T("Votre compte n'a accès à aucun écran de ce poste.", "Your account has no access to any screen of this register."), AutoSize = true, Padding = new Padding(20) });
        }
        if (post.Employees.CanView(typeof(CartPanel))) Controls.Add(new CartPanel(post) { Dock = DockStyle.Right });
    }
}
