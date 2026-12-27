using System.Globalization;
using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Avalonia.Threading;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using ContractEvent = StillDeep.Intelligence.Contracts.V1.Event;
using RpcException = Grpc.Core.RpcException;
using StatusCode = Grpc.Core.StatusCode;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Post window: header (store and post, tabs, link, messages, pause, employee), offline and clock banners, then the current
/// screen. Sign-in, shift opening and pause replace the tabs while the register is not the employee's: everything comes
/// from the contract (<see cref="PostScreen"/>), the session as well as the link, the clock and the notices.
/// </summary>
// The window releases its screens and its conversations panel when it closes (OnClosed), like an Avalonia window.
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "Libere dans OnClosed.")]
public partial class MainShell : Window, IScanWindow
{
    /// <summary>Below this width, the tabs move to their own row, under the post and the employee.</summary>
    private const double NarrowWidth = 1520;

    /// <summary>Below this width, the tabs lose their icon to fit on one row.</summary>
    private const double CompactWidth = 1180;

    private readonly PosContext _context;

    /// <summary>Every call this window makes to the POS core (MainShell.Core.cs); each tab has its own.</summary>
    private readonly ShellCore _core;
    private readonly IReadOnlyList<PosTab> _tabs;
    private readonly Dictionary<int, PosView> _views = [];
    private readonly List<IDisposable> _subscriptions = [];
    private readonly List<Window> _dialogs = [];
    private readonly ChatPanel _chat;
    private readonly DispatcherTimer _toastTimer = new();
    private int _active = -1;
    private bool _pausing;

    public MainShell(PosContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _core = new ShellCore(context.Screen);
        context.Shell = this;
        InitializeComponent();
        if (context.Design.Header is { } header) Header.Resources.MergedDictionaries.Add(new ResourceInclude(header) { Source = header });
        StoreName.IsVisible = !context.Design.LogoSaysName;
        TabBar.LayoutUpdated += (_, _) => MoveTabPill();
        Title = context.Design.Title(Lang);
        PostName.Text = Title;
        MessagesText.Text = L("Messages", "Messages");
        PauseText.Text = L("Pause", "Pause");
        ToolTip.SetTip(PauseButton, L("Verrouille la caisse : seul votre badge ou votre mot de passe la reprend",
            "Locks the register: only your badge or your password unlocks it"));
        CloseShiftText.Text = L("Fermer le quart", "Close the shift");
        SignOutText.Text = L("Se déconnecter", "Sign out");
        _tabs = context.Design.Tabs(context, Tabs());

        // Conversations and assistant: the shift's chat, on the right of the window.
        _chat = new ChatPanel(context);
        _chat.Changed += ShowUnread;
        ChatHost.Content = _chat;
        _subscriptions.Add(Screen.Chat.Listen(OnAssistantAsync));

        // Sign-in, shift and pause: the contract's session; the post's link, startup and clock: its events.
        _subscriptions.Add(Screen.Session.Listen(_ => Rendered()));
        _subscriptions.Add(Screen.Events.Listen(_ => Rendered(), ContractEvent.PayloadOneofCase.RegisterLinkChanged,
            ContractEvent.PayloadOneofCase.RegisterStartupChanged, ContractEvent.PayloadOneofCase.RegisterClockChanged));
        _subscriptions.Add(Screen.Events.Listen(OnNoticeAsync, ContractEvent.PayloadOneofCase.Notice, ContractEvent.PayloadOneofCase.DuplicateOffered));
        _subscriptions.Add(Screen.Events.OnResumed(Rendered));

        // Every keystroke, click or scroll is activity at the post (lock after inactivity).
        AddHandler(KeyDownEvent, NoteActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, NoteActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerWheelChangedEvent, NoteActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        SizeChanged += (_, e) =>
        {
            HeaderGrid.Classes.Set("compact", e.NewSize.Width < CompactWidth);
            HeaderGrid.Classes.Set("narrow", e.NewSize.Width < NarrowWidth);
        };
        _toastTimer.Tick += (_, _) => HideToast();
        Render();
    }

    private PostScreen Screen => _context.Screen;

    private SaleCart Cart => _context.Cart;

    private Lang Lang => _context.Lang;

    private string L(string french, string english) => Lang.L(french, english);

    /// <summary>The post's sale screen, once opened.</summary>
    public SaleView? Sale => _views.Values.OfType<SaleView>().FirstOrDefault();

    private CustomersView? Customers => _views.Values.OfType<CustomersView>().FirstOrDefault();

    private HistoryView? History => _views.Values.OfType<HistoryView>().FirstOrDefault();

    /// <summary>The register sells everything; grooming and walks are booked at the counter, in their agenda.</summary>
    private List<PosTab> Tabs()
    {
        Func<Appointment, Task> cashOut = CashOutAsync;
        return
        [
            new("Vente", L("Vente", "Sale"), "vente", typeof(SaleView), () => new SaleView(_context, productKind: null)),
            new("Adoption", L("Adoption", "Adoption"), "adoption", typeof(AdoptionView), () => new AdoptionView(_context)),
            new("Clients", L("Clients", "Customers"), "clients", typeof(CustomersView), () => new CustomersView(_context)),
            new("Toilettage", L("Toilettage", "Grooming"), "toilettage", typeof(AgendaView), () => new AgendaView(_context, ServiceFamily.Grooming, cashOut)),
            new("Promenades", L("Promenades", "Dog walks"), "promenade", typeof(AgendaView), () => new AgendaView(_context, ServiceFamily.Walks, cashOut)),
            new("Locations", L("Locations", "Rentals"), "location", typeof(RentalsView), () => new RentalsView(_context)),
            new("Factures", L("Factures", "Invoices"), "facture", typeof(HistoryView), () => new HistoryView(_context)),
            new("Matériel", L("Matériel", "Devices"), "imprimante", typeof(DevicesView), () => new DevicesView(_context)),
        ];
    }

    private Task Rendered()
    {
        Render();
        return Task.CompletedTask;
    }

    /// <summary>
    /// What the window shows, read again from the contract: sign-in, shift opening, pause or tabs; then the header, the link
    /// and the post's banners.
    /// </summary>
    private void Render()
    {
        SessionState state = Screen.State;
        if (!SessionRights.SignedIn(state))
        {
            // Sign-in screen already shown: kept as is (list loaded, password being typed).
            LeaveTabs();
            ShowGate<LoginView>(() => new LoginView(_context));
        }
        else if (state.Shift is null)
        {
            // Signed in but without a shift: the employee declares their cash float before selling.
            LeaveTabs();
            ShowGate<ShiftOpenView>(() => new ShiftOpenView(_context));
        }
        else if (state.Shift.Status == ShiftStatus.Paused)
        {
            // During a pause, the register is locked: the tabs stay as they are behind, hidden.
            if (_active >= 0 && _views.TryGetValue(_active, out PosView? behind)) behind.Hidden();
            ShowGate<PauseView>(() => new PauseView(_context));
        }
        else
        {
            // Back from pause: the tab hidden by the pause resumes its cycle (subscriptions, scan, timer), not only its display.
            bool resumed = Gate.Content is PauseView;
            CloseGate();
            if (_active < 0) _ = ActivateAsync(FirstAllowedTab());
            else
            {
                ShowTabViews();
                if (resumed && _views.TryGetValue(_active, out PosView? back)) _ = back.ShownAsync();
            }
        }
        RenderHeader();
    }

    private void RenderHeader()
    {
        bool tabs = Gate.Content is null;
        Header.IsVisible = tabs;
        ChatHost.IsVisible = tabs && _chat.IsOpen;
        StoreName.Text = Screen.StoreName;
        string employee = Screen.State.User?.DisplayName ?? string.Empty;
        EmployeeName.Text = employee;
        EmployeeInitials.Text = Initials(employee);
        MenuStore.Text = Screen.StoreName;
        MenuWho.Text = employee;
        PauseButton.IsEnabled = !_pausing;
        RenderTabButtons();

        ConnectionText.Text = Screen.Sync.Barred ? L("Poste en double", "Duplicate register") : LinkWords.Desk(Screen.Sync.Link, Lang);
        ToolTip.SetTip(Connection, ConnectionText.Text);
        Connection.Classes.Set("off", Screen.Sync.Link != HostLinkState.Online);
        OfflineBanner.IsVisible = !Screen.ServerConnected;
        OfflineText.Text = Screen.Sync.Barred
            ? L("Ce poste est déjà en service sur une autre machine : le serveur le refuse et la vente est arrêtée. Arrêtez l'autre machine, puis redémarrez celle-ci.",
                "This register is already running on another machine: the server refuses it and selling is stopped. Stop the other machine, then restart this one.")
            : L("Hors ligne : les ventes s'enregistrent sur le poste et partiront au serveur au retour du réseau. Stock, cartes et coupons ne sont pas vérifiés.",
                "Offline: sales are saved on the register and will go to the server when the network is back. Stock, cards and coupons are not checked.");
        ClockBanner.IsVisible = Screen.Clock.Warning is { Length: > 0 };
        ClockText.Text = Screen.Clock.Warning;
        _chat.Refresh();
        ShowUnread();
    }

    /// <summary>The tab buttons offered to the signed-in employee, in the post's order; the current tab raised.</summary>
    /// <summary>
    /// Buttons of the allowed tabs. They are rebuilt only if the list changes (the employee's rights): otherwise only the
    /// current tab changes class, which lets its colour fade and the pill slide.
    /// </summary>
    private void RenderTabButtons()
    {
        List<int> allowed = [.. Enumerable.Range(0, _tabs.Count).Where(i => SessionAccess.CanView(Screen.State, _tabs[i].View))];
        string shown = string.Join('|', allowed.Select(i => _tabs[i].Label));
        if (shown != _shownTabs)
        {
            _shownTabs = shown;
            TabBar.Children.Clear();
            foreach (int index in allowed)
            {
                Button button = new()
                {
                    Tag = index,
                    Classes = { "nav" },
                    Content = new StackPanel
                    {
                        Classes = { "btn" },
                        Children =
                        {
                            new Icon { Kind = _tabs[index].Icon, Size = 16, Classes = { "tab-icon" } },
                            new TextBlock { Text = _tabs[index].Label },
                        },
                    },
                };
                button.Click += async (_, _) => await ActivateAsync(index);
                TabBar.Children.Add(button);
            }
        }
        foreach (Button button in TabBar.Children.OfType<Button>()) button.Classes.Set("current", button.Tag is int index && index == _active);
    }

    private Rect _pillAt;

    /// <summary>Labels of the shown tabs, so the buttons are rebuilt only if this list changes.</summary>
    private string _shownTabs = string.Empty;

    /// <summary>Duration of the pill's slide; the new tab's screen appears when it arrives.</summary>
    private static readonly TimeSpan TabSlide = TimeSpan.FromMilliseconds(220);

    /// <summary>
    /// The pill follows the current tab (after each layout: change of tab, width, language). It is placed by its margin; the
    /// compositor slides its move (SlideTabPill). Nothing moves if the tab did not change place.
    /// </summary>
    private void MoveTabPill()
    {
        if (TabBar.Children.OfType<Button>().FirstOrDefault(b => b.Classes.Contains("current")) is not { } current)
        {
            TabPill.IsVisible = false;
            return;
        }
        Rect at = current.Bounds;
        if (at == _pillAt && TabPill.IsVisible) return;
        bool first = !TabPill.IsVisible || _pillAt.Width == 0;
        _pillAt = at;
        // First placement: no slide from the left edge.
        Transitions? kept = TabPill.Transitions;
        if (first) TabPill.Transitions = null;
        TabPill.Width = at.Width;
        TabPill.Height = at.Height;
        TabPill.Margin = new Thickness(at.X, at.Y, 0, 0);
        TabPill.IsVisible = true;
        if (first) TabPill.Transitions = kept;
        else SlideTabPill();
    }

    /// <summary>
    /// The pill's slide handed to the compositor (render thread): it stays smooth even while the screen's thread prepares the
    /// opening tab. Set after the first placement, so the pill does not arrive from the left edge.
    /// </summary>
    private void SlideTabPill()
    {
        if (ElementComposition.GetElementVisual(TabPill) is not { ImplicitAnimations: null } visual) return;
        Compositor compositor = visual.Compositor;
        Vector3DKeyFrameAnimation slide = compositor.CreateVector3DKeyFrameAnimation();
        slide.Target = "Offset";
        slide.InsertExpressionKeyFrame(1f, "this.FinalValue", new CubicEaseOut());
        slide.Duration = TabSlide;
        ImplicitAnimationCollection animations = compositor.CreateImplicitAnimationCollection();
        animations["Offset"] = slide;
        visual.ImplicitAnimations = animations;
    }

    /// <summary>
    /// Waits until the next frame is drawn: the pill has received its new place before the screen's work. At most 100 ms, in
    /// case no frame comes (minimised window).
    /// </summary>
    private async Task NextFrameAsync()
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        TaskCompletionSource drawn = new();
        top.RequestAnimationFrame(_ => drawn.TrySetResult());
        try
        {
            await drawn.Task.WaitAsync(TimeSpan.FromMilliseconds(100));
        }
        catch (TimeoutException)
        {
            // No frame (minimised window): the tab opens anyway.
        }
    }

    /// <summary>Sign-in, shift opening or pause in place of the tabs; the same screen already shown stays as is.</summary>
    private void ShowGate<TView>(Func<TView> create) where TView : PosView
    {
        if (Gate.Content is TView) return;
        CloseGate();
        TView view = create();
        Gate.Content = view;
        TabViews.IsVisible = false;
        _ = view.ShownAsync();
    }

    private void CloseGate()
    {
        if (Gate.Content is not PosView gate) return;
        Gate.Content = null;
        gate.Hidden();
        gate.Dispose();
    }

    /// <summary>Opens the requested tab; its screen, kept from one visit to the next, comes back as it was left.</summary>
    private async Task ActivateAsync(int index)
    {
        // Same decision as the hidden button: a tab requested without the right does not open.
        if (index < 0 || index >= _tabs.Count || !SessionAccess.CanView(Screen.State, _tabs[index].View)) return;
        if (index == _active && Gate.Content is null) return;
        bool slides = _active >= 0 && TabPill.IsVisible && Gate.Content is null;
        if (_active >= 0 && _views.TryGetValue(_active, out PosView? previous)) previous.Hidden();
        _active = index;
        // The pill goes first: its new place goes to the compositor (two frames: layout, then send), which slides it on its own
        // thread. The screen prepares during the slide and appears only on arrival: drawing a new screen mid-way made the pill
        // jump. Another tab requested in the meantime wins.
        RenderTabButtons();
        Task arrived = slides ? Task.Delay(TabSlide) : Task.CompletedTask;
        await NextFrameAsync();
        await NextFrameAsync();
        if (_active != index) return;
        // A new screen is built during the slide, but enters the window only on arrival: placing it there, even hidden, sends all
        // its visuals to the compositor and kept it busy mid-way.
        if (!_views.TryGetValue(index, out PosView? view))
        {
            view = _tabs[index].Create();
            view.IsVisible = false;
            _views[index] = view;
        }
        await arrived;
        // Only if it is still this tab's screen: a sign-out during the wait has already released it.
        if (_views.GetValueOrDefault(index) == view && !TabViews.Children.Contains(view)) TabViews.Children.Add(view);
        // Another tab requested, or register locked (pause) during the wait: the screen stays hidden, it will resume on return.
        if (_active != index || Gate.Content is not null) return;
        ShowTabViews();
        await view.ShownAsync();
    }

    /// <summary>Only the current tab is visible; the others stay alive, hidden.</summary>
    private void ShowTabViews()
    {
        TabViews.IsVisible = true;
        foreach ((int index, PosView view) in _views) view.IsVisible = index == _active;
    }

    private int FirstAllowedTab()
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (SessionAccess.CanView(Screen.State, _tabs[i].View)) return i;
        }
        return -1;
    }

    /// <summary>An employee's screens (rights, discounts) do not serve the next one.</summary>
    private void LeaveTabs()
    {
        if (_active >= 0 && _views.TryGetValue(_active, out PosView? shown)) shown.Hidden();
        foreach (PosView view in _views.Values) view.Dispose();
        _views.Clear();
        TabViews.Children.Clear();
        _active = -1;
        // The paid sale of the closed shift (Reprint, Gift receipt) is not the next one's.
        Cart.StartNew();
    }

    /// <summary>Tab by its key: its French label, whatever the post's language.</summary>
    private int IndexOf(string key)
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (string.Equals(_tabs[i].Key, key, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    /// <summary>The tab shown is the sale's: its notices go through its own banner.</summary>
    internal bool ShowsSale => Gate.Content is null && _active >= 0 && _views.GetValueOrDefault(_active) is SaleView;

    /// <summary>Customers tab on this customer's record, the given purchase already selected (receipt scanned at the sale).</summary>
    public async Task ShowCustomerAsync(Guid memberId, Guid? transactionId)
    {
        await ActivateAsync(IndexOf("Clients"));
        if (Customers is { } customers) await customers.ShowAsync(memberId, transactionId);
    }

    /// <summary>Invoices tab on this sale (receipt without a customer).</summary>
    public async Task ShowInvoiceAsync(Guid transactionId)
    {
        await ActivateAsync(IndexOf("Factures"));
        if (History is { } history) await history.ShowAsync(transactionId);
    }

    /// <summary>The post's sale tab, shown and ready; null if the post has none or the employee has no right to it.</summary>
    private async Task<SaleView?> SaleShownAsync()
    {
        int sale = IndexOf("Vente");
        await ActivateAsync(sale >= 0 ? sale : IndexOf("Encaisser"));
        return Sale;
    }

    /// <summary>
    /// Sends the appointment to the register and switches to the sale tab. The service is read again from the post's
    /// catalogue (<c>CatalogService.GetItem</c>): inactive or unknown, the window says so.
    /// </summary>
    private async Task CashOutAsync(Appointment appointment)
    {
        string gone = L($"{appointment.ServiceName} n'est plus en vente (inactif ou sans prix) : voyez la configuration.",
            $"{appointment.ServiceName} is no longer for sale (inactive or without a price): check the setup.");
        try
        {
            if (await _core.ServiceAsync(appointment.ServiceProductId) is not { IsActive: true })
            {
                Notify(gone, warning: true);
                return;
            }
        }
        catch (RpcException ex)
        {
            Notify(Screen.Explain(ex), warning: true);
            return;
        }
        if (await SaleShownAsync() is { } sale) await sale.AddAppointmentAsync(SaleAppointment.From(appointment));
    }

    /// <summary>Reservation resumed at the register from the customer's file: the sale shows, a refusal is told there.</summary>
    public async Task ResumeReservationAsync(Guid transactionId)
    {
        if (await SaleShownAsync() is { } sale) await sale.ResumeReservationAsync(transactionId);
    }

    /// <summary>
    /// Item added to the sale from a conversation or an item record; the refusal's text, or null when the item is offered. The
    /// sale tab is created if needed (the salon opens on the agenda).
    /// </summary>
    public async Task<string?> OfferToSaleAsync(string productId)
    {
        SaleView? sale = Sale ?? await SaleShownAsync();
        if (sale is null) return L("Vente indisponible.", "Sale unavailable.");
        try
        {
            return await sale.OfferProductAsync(productId);
        }
        catch (RpcException ex)
        {
            return Screen.Explain(ex);
        }
    }

    /// <summary>
    /// Add asked by the assistant to the post's sale (<c>ai_cart_changed</c>): the line arrives in the cart through its own
    /// events; here we tell what was added, or why nothing was. An item that needs a detail (weight, price, rental) opens its
    /// dialog at the sale, outside the delivery: the chat stream does not wait for the dialog to close. A question from another
    /// sale does not concern this post.
    /// </summary>
    private Task OnAssistantAsync(ChatEvent received)
    {
        if (received.PayloadCase != ChatEvent.PayloadOneofCase.AiCartChanged) return Task.CompletedTask;
        ChatAiCartChangedEvent cart = received.AiCartChanged;
        if (cart.ByRegister || cart.CartId.Length == 0 || !string.Equals(cart.CartId, Cart.CartId, StringComparison.OrdinalIgnoreCase)) return Task.CompletedTask;
        if (cart.Added)
        {
            NotifySuccess(cart.Message);
        }
        else if (cart.NeedsDetailsProductId.Length > 0)
        {
            Notify(cart.Message, warning: false);
            string productId = cart.NeedsDetailsProductId;
            // A dialog fault goes up to the window's handler (the register stays open) instead of getting lost.
            Dispatcher.UIThread.Post(async () => await OfferDetailsAsync(productId), DispatcherPriority.Background);
        }
        else
        {
            Notify(cart.Message.Length > 0 ? cart.Message : Screen.Refusals.Of(cart.RefusalCode) ?? cart.RefusalCode, warning: true);
        }
        return Task.CompletedTask;
    }

    /// <summary>Detail dialog of an item the assistant could not add alone; a refusal is told after it.</summary>
    private async Task OfferDetailsAsync(string productId)
    {
        if (await OfferToSaleAsync(productId) is { } refused) Notify(refused, warning: true);
    }

    /// <summary>Notice codes the window tells on any screen (shift gestures): the sale and checkout leave them.</summary>
    internal static bool ShownByShell(string code) => code is "shift_sale_at_pause" or "shift_sale_not_cancelled";

    /// <summary>A screen's notice: in the sale's banner when it is on screen, otherwise as a toast at the bottom of the window.</summary>
    public void Notify(string message, bool warning)
    {
        if (ShowsSale && Sale is { } sale) sale.Notify(message, warning);
        else ShowToast(message, warning, success: false);
    }

    /// <summary>Success notice (reservation cancelled, money to give back), long enough to read the amount.</summary>
    public void NotifySuccess(string message)
    {
        if (ShowsSale && Sale is { } sale) sale.Notify(message, warning: false);
        else ShowToast(message, warning: false, success: true);
    }

    /// <summary>
    /// The post's notices in its language: the sale screen shows its own in its banner; elsewhere (invoices, customers, agenda)
    /// they show as a toast. Shift gestures are told on any screen. The offered duplicate is asked for here.
    /// </summary>
    private async Task OnNoticeAsync(ContractEvent received)
    {
        if (received.PayloadCase == ContractEvent.PayloadOneofCase.DuplicateOffered)
        {
            await OfferDuplicateAsync(received.DuplicateOffered);
            return;
        }
        NoticeEvent notice = received.Notice;
        // Sign-in, opening and pause tell the refused badge themselves, from their own wait: never twice.
        if (Gate.Content is LoginView or ShiftOpenView or PauseView && BadgeNotices.ToldByWait(notice.Code)) return;
        if (ShownByShell(notice.Code) || !ShowsSale)
        {
            ShowToast(notice.Message, notice.Level is NoticeLevel.Warning or NoticeLevel.Error, notice.Level == NoticeLevel.Success);
        }
    }

    /// <summary>The MEV-WEB account offers a duplicate of the receipt just printed: the post prints it again from the original it keeps.</summary>
    private async Task OfferDuplicateAsync(PrintingDuplicateOfferedEvent offer)
    {
        bool print = await ConfirmAsync(L("Duplicata", "Duplicate"),
            L("Imprimer le duplicata du commerçant (à ne pas remettre au client) ?", "Print the merchant duplicate (not to be given to the customer)?"),
            L("Imprimer", "Print"));
        if (!print) return;
        try
        {
            await _core.PrintReceiptCopyAsync(offer.PrintId);
        }
        catch (RpcException ex)
        {
            Notify(Screen.Explain(ex), warning: true);
        }
    }

    private void ShowToast(string text, bool warning, bool success)
    {
        ToastText.Text = text;
        Toast.Classes.Set("warn", warning);
        Toast.Classes.Set("ok", !warning);
        Toast.IsVisible = true;
        // A warning (change to give by hand) stays long enough to be read, so does an amount to give back.
        _toastTimer.Interval = TimeSpan.FromSeconds(warning ? 12 : success ? 8 : 5);
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HideToast()
    {
        _toastTimer.Stop();
        Toast.IsVisible = false;
    }

    /// <summary>
    /// Opens a dialog over the register (or over the dialog already open) and waits for its answer; the window goes under a
    /// veil while the dialog is open. The rule the dialog declares is checked here, for every
    /// caller. Refused, or closed without an answer: the default value.
    /// </summary>
    public async Task<T?> ShowDialogAsync<T>(Window dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (!SessionAccess.CanView(Screen.State, dialog.GetType()))
        {
            Notify(L("Votre compte n'a pas accès à cet écran.", "Your account has no access to this screen."), warning: true);
            return default;
        }
        Window owner = _dialogs.Count > 0 ? _dialogs[^1] : this;
        _dialogs.Add(dialog);
        Veil.IsVisible = true;
        try
        {
            return await dialog.ShowDialog<T?>(owner);
        }
        finally
        {
            _dialogs.Remove(dialog);
            Veil.IsVisible = _dialogs.Count > 0;
        }
    }

    /// <summary>Yes or no to a gesture (<see cref="ConfirmDialog"/>).</summary>
    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string? cancelText = null, bool danger = false)
        => await ShowDialogAsync<bool>(new ConfirmDialog(_context, title, message, confirmText, cancelText, danger));

    /// <summary>A notice to read, closed with a single button (refusal of a record opened from the sale).</summary>
    public Task ShowMessageAsync(string title, string message)
        => ShowDialogAsync<bool>(new ConfirmDialog(_context, title, message, L("OK", "OK"), cancelText: string.Empty));

    /// <summary>A line of text (<see cref="TextPromptDialog"/>); null if the dialog is closed without saving.</summary>
    public Task<string?> PromptAsync(string title, string initial) => ShowDialogAsync<string>(new TextPromptDialog(_context, title, initial));

    private void OnMessages(object? sender, RoutedEventArgs e)
    {
        _chat.Toggle();
        ChatHost.IsVisible = _chat.IsOpen;
    }

    private void ShowUnread()
    {
        MessagesButton.IsVisible = _chat.Available;
        UnreadBadge.IsVisible = _chat.UnreadTotal > 0;
        UnreadText.Text = _chat.UnreadTotal > 9 ? "9+" : _chat.UnreadTotal.ToString(Lang.Culture);
        ChatHost.IsVisible = Gate.Content is null && _chat.IsOpen;
    }

    /// <summary>Pause locks the register; a failure is told as a notice, without one more window.</summary>
    private async void OnPause(object? sender, RoutedEventArgs e)
    {
        if (Screen.State.Shift is not { } shift) return;
        _pausing = true;
        PauseButton.IsEnabled = false;
        try
        {
            // The sale in progress is settled as at the register's pause: unpaid cancelled, paid kept.
            await _core.PauseAsync(shift.ShiftId);
        }
        catch (RpcException ex)
        {
            Notify(Screen.Explain(ex), warning: true);
        }
        finally
        {
            _pausing = false;
            PauseButton.IsEnabled = true;
        }
    }

    /// <summary>The sale in progress belongs to the shift: closed with it, it could no longer be paid.</summary>
    private async void OnCloseShift(object? sender, RoutedEventArgs e)
    {
        EmployeeButton.Flyout?.Hide();
        await ShiftCloseDialog.ShowAsync(_context, other: null, saleInProgress: () => Cart.HasLines);
    }

    /// <summary>Signing out leaves the shift open: a colleague takes over.</summary>
    private async void OnSignOut(object? sender, RoutedEventArgs e)
    {
        EmployeeButton.Flyout?.Hide();
        try
        {
            await _core.SignOutAsync();
        }
        catch (RpcException ex)
        {
            Notify(Screen.Explain(ex), warning: true);
        }
    }

    private void NoteActivity(object? sender, RoutedEventArgs e) => Screen.NoteActivity();

    /// <summary>The employee's initials for their avatar: « Caroline Caisse » gives « CC ».</summary>
    internal static string Initials(string name)
        => string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));

    protected override void OnClosed(EventArgs e)
    {
        _toastTimer.Stop();
        foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
        _subscriptions.Clear();
        CloseGate();
        foreach (PosView view in _views.Values) view.Dispose();
        _views.Clear();
        _chat.Dispose();
        if (ReferenceEquals(_context.Shell, this)) _context.Shell = null;
        base.OnClosed(e);
    }
}
