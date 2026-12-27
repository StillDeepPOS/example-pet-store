using SimplePetStore.Core;
using StillDeep.Pos.Lib;
using StillDeep.Intelligence.Contracts.V1;

namespace SimplePetStore.Forms;

/// <summary>
/// The window of the post. It starts StillDeep, then shows what the session asks for:
/// sign in → open the shift → the register's work → paused → ... The session comes from the
/// register (<see cref="StillDeepPost.OnSessionChanged"/>); this window never decides by itself who is signed in.
/// </summary>
public sealed class PostWindow : Form
{
    private readonly string _title;
    private readonly Func<StillDeepPost, Control> _createWork;
    private readonly Label _who = new() { AutoSize = true, Padding = new Padding(0, 6, 12, 0) };
    private readonly FlowLayoutPanel _header = new() { Dock = DockStyle.Top, AutoSize = true };
    private readonly Panel _body = new() { Dock = DockStyle.Fill };
    private readonly ProgressBar _startBar = new() { Width = 420, Style = ProgressBarStyle.Marquee };
    private readonly Label _startStep = new() { AutoSize = true, MaximumSize = new Size(600, 0) };
    private StillDeepPost? _post;
    private Control? _work;
    private string _workRights = string.Empty;
    private IDisposable? _session;
    private IAsyncDisposable? _previews;
    private bool _stopped;

    /// <param name="title">Name of the register, in the title bar (« Boutique »).</param>
    /// <param name="createWork">Builds the register's work screen once the shift is open.</param>
    public PostWindow(string title, Func<StillDeepPost, Control> createWork)
    {
        _title = title;
        _createWork = createWork;
        Text = title;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Width = 1280;
        Height = 760;
        StartPosition = FormStartPosition.CenterScreen;

        _header.Controls.Add(_who);
        _header.Controls.Add(Ui.Button(Lang.T("Pause", "Pause"), OnPause));
        _header.Controls.Add(Ui.Button(Lang.T("Fermer le quart", "Close the shift"), OnCloseShift));
        _header.Controls.Add(Ui.Button(Lang.T("Se déconnecter", "Sign out"), OnSignOut));
        _header.Visible = false;
        Controls.Add(_body);
        Controls.Add(_header);
        FlowLayoutPanel starting = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(20) };
        starting.Controls.Add(new Label { Text = Lang.T("Démarrage du poste…", "Starting the register…"), AutoSize = true });
        starting.Controls.Add(_startBar);
        starting.Controls.Add(_startStep);
        _body.Controls.Add(starting);
    }

    /// <summary>The step the post is at while it starts: its text, and how far when it can be counted.</summary>
    private void ShowStartup(PosStartupSync sync)
    {
        (string text, int? percent) = sync.State switch
        {
            PosStartupSyncState.Connecting => (Lang.T("Connexion au serveur…", "Connecting to the server…"), (int?)null),
            PosStartupSyncState.DownloadingExtension when sync.Download is { } d => (
                Lang.T($"Téléchargement de l'extension {d.Code} {d.Version} : {d.ReceivedBytes / 1024:N0} Ko sur {d.TotalBytes / 1024:N0} Ko…",
                    $"Downloading the {d.Code} extension {d.Version}: {d.ReceivedBytes / 1024:N0} KB of {d.TotalBytes / 1024:N0} KB…"),
                d.TotalBytes > 0 ? (int)(d.ReceivedBytes * 100 / d.TotalBytes) : 0),
            PosStartupSyncState.Delivering => (Lang.T($"Envoi des ventes en attente : {sync.Remaining} restante(s)…",
                $"Sending the waiting sales: {sync.Remaining} left…"), null),
            PosStartupSyncState.LoadingExtensions => (Lang.T("Chargement des extensions…", "Loading the extensions…"), null),
            PosStartupSyncState.Offline => (Lang.T("Serveur injoignable : la caisse s'ouvre hors ligne…", "Server unreachable: the register opens offline…"), null),
            _ => (Lang.T("Vérification du poste…", "Checking the register…"), null),
        };
        _startStep.Text = text;
        _startBar.Style = percent is null ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
        _startBar.Value = percent ?? 0;
    }

    /// <summary>Starts StillDeep inside this process, then follows the session.</summary>
    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            _post = await StillDeepPost.StartAsync(Lang.Culture, new Progress<PosStartupSync>(ShowStartup));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Ui.Error(Lang.T("Le poste n'a pas démarré : ", "The register did not start: ") + StillDeepPost.ExplainStart(ex));
            Close();
            return;
        }
        if (_post.MissingExtension() is { } missing)
        {
            Ui.Error(Lang.T($"L'extension « {missing} » n'est pas chargée sur ce poste. Le poste reçoit ses extensions du serveur à la connexion : vérifiez qu'il joint le serveur (README, section Réseau), puis relancez-le.",
                $"The extension \"{missing}\" is not loaded on this register. The register receives its extensions from the server when it connects: check that it reaches the server (README, Network section), then restart it."));
            Close();
            return;
        }
        Text = _post.PostLabel == _title ? _title : $"{_title} – {_post.PostLabel}";
        _session = _post.OnSessionChanged(_ => Render());
        // Any key, click or wheel in the program (dialogs included) tells the register the employee is there.
        _activity = new ActivityFilter(_post);
        Application.AddMessageFilter(_activity);
        // A post without a printer: each receipt comes back as page images, shown in a small window.
        if (_post.ShowsPrintPreviews)
        {
            _previews = _post.WatchPrintPreviews(print =>
            {
                new PrintPreviewWindow(print).Show(this);
                return Task.CompletedTask;
            });
        }
        Render();
    }

    /// <summary>The screen the session asks for. Only rebuilt when the kind of screen changes.</summary>
    private void Render()
    {
        if (_post is not { } post) return;
        SessionState session = post.Session;
        DropWorkOfAnother(session);
        _who.Text = session.User is { } user
            ? $"{user.DisplayName}{(session.Shift is { } shift ? Lang.T($" · quart {shift.Code}", $" · shift {shift.Code}") : string.Empty)}"
            : string.Empty;

        if (!post.Employees.SignedIn)
        {
            Show<LoginPanel>(() => new LoginPanel(post));
        }
        else if (post.Shift.Current is null)
        {
            // Rebuilt when the employee's shift elsewhere changes (resumed, closed from another post).
            bool stale = _body.Controls.Count > 0 && _body.Controls[0] is OpenShiftPanel open && (open.ElsewhereId != post.Shift.Elsewhere?.ShiftId || open.ResumableHere != post.Shift.CanResumeHere);
            if (stale) SwapBody(new OpenShiftPanel(post));
            Show<OpenShiftPanel>(() => new OpenShiftPanel(post));
        }
        else if (post.Shift.Paused)
        {
            Show<PausedPanel>(() => new PausedPanel(post));
        }
        else
        {
            ShowWork(post);
        }
        _header.Visible = ReferenceEquals(_body.Controls.Count > 0 ? _body.Controls[0] : null, _work);
    }

    private void Show<T>(Func<T> create) where T : Control
    {
        if (_body.Controls.Count > 0 && _body.Controls[0] is T) return;
        SwapBody(create());
    }

    /// <summary>
    /// The work screen holds what its employee may see (tabs, lists already read): it goes with them at sign-out, and is built again
    /// when their rights change.
    /// </summary>
    private void DropWorkOfAnother(SessionState session)
    {
        string rights = session.User is { } user ? $"{user.UserId}|{string.Join(',', session.Permissions.Order(StringComparer.Ordinal))}" : string.Empty;
        if (rights == _workRights) return;
        _workRights = rights;
        Control? old = _work;
        _work = null;
        old?.Dispose(); // also leaves the window
    }

    /// <summary>The register's work screen, built once for the employee; the sale of this shift is picked up again after a restart.</summary>
    private async void ShowWork(StillDeepPost post)
    {
        if (_work is not null && _body.Controls.Contains(_work)) return;
        _work ??= _createWork(post);
        SwapBody(_work);
        await Ui.RunAsync(post, null, post.Sale.StartAsync);
    }

    private void SwapBody(Control next)
    {
        foreach (Control old in _body.Controls.Cast<Control>().ToList())
        {
            _body.Controls.Remove(old);
            // The work screen is kept during a pause (its lists stay loaded); the gates are rebuilt each time.
            if (!ReferenceEquals(old, _work)) old.Dispose();
        }
        next.Dock = DockStyle.Fill;
        _body.Controls.Add(next);
    }

    private async void OnPause(object? sender, EventArgs e)
    {
        if (_post is { } post) await Ui.RunAsync(post, sender as Control, post.Shift.PauseAsync);
    }

    /// <summary>The sale belongs to the shift: it is finished or cancelled before the shift closes (even an empty cart).</summary>
    private void OnCloseShift(object? sender, EventArgs e)
    {
        if (_post is not { } post) return;
        if (post.Sale.Current is not null)
        {
            Ui.Info(Lang.T("Une vente est en cours : terminez-la ou annulez-la avant de fermer le quart.",
                "A sale is in progress: complete or cancel it before closing the shift."));
            return;
        }
        if (!Ui.Allowed<CloseShiftDialog>(post)) return;
        using CloseShiftDialog dialog = new(post);
        dialog.ShowDialog(this);
    }

    /// <summary>Signing out keeps the shift open: a coworker takes over.</summary>
    private async void OnSignOut(object? sender, EventArgs e)
    {
        if (_post is { } post) await Ui.RunAsync(post, sender as Control, post.Employees.SignOutAsync);
    }

    /// <summary>Closing the window stops StillDeep cleanly first (the sale stays on the register for the next start).</summary>
    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (_stopped || _post is not { } post) return;
        e.Cancel = true;
        _stopped = true;
        _session?.Dispose();
        if (_activity is not null) Application.RemoveMessageFilter(_activity);
        if (_previews is not null) await _previews.DisposeAsync();
        await post.DisposeAsync();
        Close();
    }

    private ActivityFilter? _activity;

    /// <summary>Reports the employee's input to the shift idle timer (<see cref="StillDeepPost.NoteActivity"/>, throttled).</summary>
    private sealed class ActivityFilter(StillDeepPost post) : IMessageFilter
    {
        private const int KeyDown = 0x0100, LeftButtonDown = 0x0201, RightButtonDown = 0x0204, MouseWheel = 0x020A;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg is KeyDown or LeftButtonDown or RightButtonDown or MouseWheel) post.NoteActivity();
            return false;
        }
    }
}
