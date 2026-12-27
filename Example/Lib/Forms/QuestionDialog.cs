using SimplePetStore.Core;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>
/// A question of an extension, asked before the register accepts a gesture (for example Pets: « Which pet is this
/// grooming for? »). Its title, message and choices come from the extension; the chosen value goes back with the same
/// gesture. When the question lets the employee search records, a search box reads them.
/// </summary>
[SignedInPage]
public sealed class QuestionDialog : Form
{
    private readonly StillDeepPost _post;
    private readonly Interaction _question;
    private readonly ListBox _choices = new() { Dock = DockStyle.Fill, DisplayMember = nameof(InteractionChoice.Label) };
    private readonly TextBox _search = new() { Width = 240 };

    private QuestionDialog(StillDeepPost post, Interaction question)
    {
        _post = post;
        _question = question;
        Text = question.Title;
        Width = 460;
        Height = 380;
        StartPosition = FormStartPosition.CenterParent;
        _choices.DataSource = question.Choices.ToList();

        Button choose = new() { Text = Lang.T("Choisir", "Choose"), AutoSize = true };
        choose.Click += (_, _) => Choose();
        _choices.DoubleClick += (_, _) => Choose();
        Button skip = Ui.Button(Lang.T("Passer", "Skip"), (_, _) => Answer(string.Empty));
        skip.Visible = !question.Required;
        Button cancel = new() { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        CancelButton = cancel;

        FlowLayoutPanel buttons = Ui.Row(choose, skip, cancel);
        buttons.Dock = DockStyle.Bottom;
        FlowLayoutPanel search = Ui.Row(new Label { Text = Lang.T("Chercher", "Search"), AutoSize = true }, _search);
        search.Visible = question.SearchDocumentType.Length > 0;
        _search.TextChanged += OnSearch;

        Controls.Add(_choices);
        Controls.Add(search);
        Controls.Add(new Label { Text = question.Message, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(8), MaximumSize = new Size(440, 0) });
        Controls.Add(buttons);
    }

    /// <summary>The value chosen, an empty value when skipped, or null when the employee gives up.</summary>
    public string? Value { get; private set; }

    /// <summary>Asks <paramref name="question"/> in a modal box (the shape <see cref="Sale.Ask"/> expects).</summary>
    public static Task<string?> AskAsync(IWin32Window? owner, StillDeepPost post, Interaction question)
    {
        using QuestionDialog dialog = new(post, question);
        return Task.FromResult(dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Value : null);
    }

    private void Choose()
    {
        if (_choices.SelectedItem is InteractionChoice choice) Answer(choice.Value);
    }

    private void Answer(string value)
    {
        Value = value;
        DialogResult = DialogResult.OK;
    }

    private async void OnSearch(object? sender, EventArgs e)
    {
        string text = _search.Text.Trim();
        if (text.Length < 2) return;
        await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<InteractionChoice> found = await _post.Sale.SearchChoicesAsync(_question, text);
            if (_search.Text.Trim() == text) _choices.DataSource = found.ToList();
        });
    }
}
