using Grpc.Core;
using SimplePetStore.Core;

namespace SimplePetStore.Forms;

/// <summary>Small helpers shared by the windows.</summary>
public static class Ui
{
    /// <summary>
    /// Runs a call to StillDeep from a button: the button is disabled meanwhile (no double click), and a refusal of the
    /// register is shown as its text, in the screen language. Returns false when the call was refused.
    /// </summary>
    public static async Task<bool> RunAsync(StillDeepPost post, Control? button, Func<Task> call)
    {
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(call);
        if (button is { Enabled: false }) return false;
        if (button is not null) button.Enabled = false;
        try
        {
            post.NoteActivity();
            await call();
            return true;
        }
        catch (RpcException ex)
        {
            Error(post.Explain(ex));
            return false;
        }
        catch (ObjectDisposedException)
        {
            return false; // the employee signed out before the answer: their screens are gone
        }
        finally
        {
            if (button is not null) button.Enabled = true;
        }
    }

    /// <summary>The employee signed in may open this dialog (<see cref="Employees.CanView"/>); otherwise says so.</summary>
    public static bool Allowed<TDialog>(StillDeepPost post) where TDialog : Form
    {
        ArgumentNullException.ThrowIfNull(post);
        if (post.Employees.CanView(typeof(TDialog))) return true;
        Error(Lang.T("Votre compte n'a pas accès à cet écran.", "Your account has no access to this screen."));
        return false;
    }

    public static void Error(string message)
        => MessageBox.Show(message, Lang.T("Refusé", "Refused"), MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static void Info(string message)
        => MessageBox.Show(message, "StillDeep", MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(string question)
        => MessageBox.Show(question, "StillDeep", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    /// <summary>A button sized to its text.</summary>
    public static Button Button(string text, EventHandler click)
    {
        Button button = new() { Text = text, AutoSize = true };
        button.Click += click;
        return button;
    }

    /// <summary>A list in details view: one row per item, selected by full row.</summary>
    public static ListView List(params (string Title, int Width)[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ListView list = new() { View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, Dock = DockStyle.Fill };
        foreach ((string title, int width) in columns) list.Columns.Add(title, width);
        return list;
    }

    /// <summary>A row of controls, left to right.</summary>
    public static FlowLayoutPanel Row(params Control[] controls)
    {
        FlowLayoutPanel row = new() { AutoSize = true, Dock = DockStyle.Top, WrapContents = true };
        row.Controls.AddRange(controls);
        return row;
    }

    /// <summary>The object behind the selected row of a list (its <c>Tag</c>), or null.</summary>
    public static T? Selected<T>(ListView list) where T : class
        => list?.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as T : null;
}
