// no-double exception (file): pointer position in the Day view (Avalonia double API), no amount.
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>Employee of the week and their number of appointments (cancelled and no-shows excluded).</summary>
public sealed record TeamMember(string Name, string Initials, int Count);

/// <summary>The « Maintenant » line, slipped among today's appointments.</summary>
public sealed record NowMarker(string Text);

/// <summary>An appointment as the views show it, already in the post's language.</summary>
public sealed record AgendaCard(
    Appointment Appointment, string Name, string? Customer, string Service, string ServiceWith, string Time, string Short,
    string State, string StateIcon, string? Held, string? PhotoUrl, string? By, string CustomerLine, string Employee, string Tooltip,
    bool Here, bool Done, bool Dim, bool Chosen);

/// <summary>A day of the week or month: its date, its load and its appointments (cards, and the « Maintenant » line).</summary>
public sealed record AgendaDay(
    DateTime Date, string Number, string Name, string Load, string AddText, string DayTip, bool IsToday, bool OutOfMonth,
    IReadOnlyList<object> Items, string? More);

/// <summary>
/// Agenda of the salon (or the walks) in four views: week (default), day per employee, month and list. Booking, customer
/// arrival and sending to the register from each. Cancel or mark no-show is confirmed and can be restored; the agenda is
/// read again every minute while it is shown (appointments booked at the other post). An appointment held by a reservation
/// shows its RV number and what is left to pay; taking payment resumes its reservation. Everything goes through the
/// contract (<c>AppointmentService</c>), days counted in the post's time (<see cref="AgendaDays"/>).
/// </summary>
[SignedInPage]
public partial class AgendaView : PosView
{
    private enum AgendaMode
    {
        List,
        Day,
        Week,
        Month,
    }

    /// <summary>Gesture offered on an appointment; <c>Rare</c>: no-show and cancel, behind « Autres », in danger colour.</summary>
    private sealed record AgendaAction(string Label, bool Main, bool Rare, Func<Task> Run);

    private const int MonthShown = 3;

    /// <summary>Below this width, a week's day is too narrow for a card's avatar beside its text.</summary>
    private const double NarrowWeek = 7 * 160;

    /// <summary>The Day view offers the touched time to the quarter hour.</summary>
    private const int TapMinutes = 15;

    /// <summary>Code returned by <c>CheckSellable</c> when the employee is not in the group that provides the service.</summary>
    private const string NotQualified = "not_qualified";

    /// <summary>Start of the week: the store's, the same in both languages.</summary>
    private static readonly CultureInfo s_weekCulture = CultureInfo.GetCultureInfo("fr-CA");

    /// <summary>View chosen per post and per schedule: it survives the employee's sign-out.</summary>
    private static readonly Dictionary<string, AgendaMode> s_modes = new(StringComparer.Ordinal);

    private readonly ServiceFamily _family;
    private readonly Func<Appointment, Task> _cashOut;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMinutes(1) };

    private DateTime _day;
    private List<Appointment> _appointments = [];

    /// <summary>Photo of each appointment's animal (subject_document_id), when its record has one.</summary>
    private IReadOnlyDictionary<string, string> _photos = new Dictionary<string, string>();
    private string? _chosen;
    private string? _moreFor;
    private AgendaMode? _shownMode;
    private DateTime _shownDay;

    /// <summary>Every call this screen makes to the POS core (AgendaView.Core.cs).</summary>
    private readonly AgendaCore _core;

    public AgendaView(PosContext context, ServiceFamily family, Func<Appointment, Task> cashOut) : base(context)
    {
        _core = new AgendaCore(context.Screen);
        InitializeComponent();
        _family = family;
        _cashOut = cashOut;
        _day = _shownDay = Today;
        _refresh.Tick += async (_, _) => await LoadAsync();

        Title.Text = Walks ? L("Promenades", "Dog walks") : L("Toilettage", "Grooming");
        TodayButton.Content = L("Aujourd'hui", "Today");
        ToolTip.SetTip(PreviousButton, L("Période précédente", "Previous period"));
        ToolTip.SetTip(NextButton, L("Période suivante", "Next period"));
        Avalonia.Automation.AutomationProperties.SetName(PreviousButton, L("Période précédente", "Previous period"));
        Avalonia.Automation.AutomationProperties.SetName(NextButton, L("Période suivante", "Next period"));
        DayMode.Content = L("Jour", "Day");
        WeekMode.Content = L("Semaine", "Week");
        MonthMode.Content = L("Mois", "Month");
        ListMode.Content = L("Liste", "List");
        NewText.Text = Walks ? L("Nouvelle promenade", "New walk") : L("Nouveau rendez-vous", "New appointment");
        TeamLabel.Text = Walks ? L("Promeneurs", "Walkers") : L("Équipe", "Team");
        ListHead.Titles(L("Heure", "Time"), L("Service", "Service"), L("Client", "Customer"), Walks ? L("Promeneur", "Walker") : L("Employé", "Employee"), L("État", "Status"));
        ToolTip.SetTip(CloseSelectionButton, L("Fermer", "Close"));
        DayPicker.SelectedDate = _day;
        Week.SizeChanged += (_, e) => Week.Classes.Set("narrow", e.NewSize.Width < NarrowWeek);
    }

    private bool Walks => _family == ServiceFamily.Walks;

    private DateTime Today => AgendaDays.Today(Screen);

    /// <summary>The post's time now: the « Maintenant » line is placed among today's appointments.</summary>
    private DateTime Now => AgendaDays.Local(Screen, Timestamp.FromDateTime(DateTime.UtcNow));

    private CultureInfo DateCulture => Lang.Culture;

    /// <summary>View chosen for this post; the week by default.</summary>
    private AgendaMode Mode
    {
        get => s_modes.TryGetValue(ModeKey, out AgendaMode mode) ? mode : AgendaMode.Week;
        set => s_modes[ModeKey] = value;
    }

    private string ModeKey => $"{Screen.Local.PostUuid}/{_family}";

    // ---- Screen shown or hidden ------------------------------------------------------------------------------------------

    /// <summary>Tab shown: the every-minute re-read starts and the agenda is read again.</summary>
    public override async Task ShownAsync()
    {
        _refresh.Start();
        await LoadAsync();
    }

    /// <summary>Tab hidden: no more background re-read.</summary>
    public override void Hidden() => _refresh.Stop();

    // ---- Navigation ------------------------------------------------------------------------------------------------------

    private async void OnPrevious(object? sender, RoutedEventArgs e) => await MoveAsync(-1);

    private async void OnNext(object? sender, RoutedEventArgs e) => await MoveAsync(1);

    private async void OnToday(object? sender, RoutedEventArgs e) => await GoToAsync(Today);

    private async void OnDayPicked(object? sender, SelectionChangedEventArgs e)
    {
        if (DayPicker.SelectedDate is { } picked && picked.Date != _day) await GoToAsync(picked);
    }

    private async void OnDayMode(object? sender, RoutedEventArgs e) => await ShowModeAsync(AgendaMode.Day);

    private async void OnWeekMode(object? sender, RoutedEventArgs e) => await ShowModeAsync(AgendaMode.Week);

    private async void OnMonthMode(object? sender, RoutedEventArgs e) => await ShowModeAsync(AgendaMode.Month);

    private async void OnListMode(object? sender, RoutedEventArgs e) => await ShowModeAsync(AgendaMode.List);

    private Task MoveAsync(int direction) => GoToAsync(Mode switch
    {
        AgendaMode.Week => _day.AddDays(7 * direction),
        AgendaMode.Month => _day.AddMonths(direction),
        _ => _day.AddDays(direction),
    });

    private async Task GoToAsync(DateTime day)
    {
        _day = day.Date;
        DayPicker.SelectedDate = _day;
        await LoadAsync();
    }

    private async Task ShowModeAsync(AgendaMode mode)
    {
        Mode = mode;
        await LoadAsync();
    }

    /// <summary>Period read: the week, the six weeks of the month grid, or the day.</summary>
    private (DateTime From, DateTime To) Range()
    {
        switch (Mode)
        {
            case AgendaMode.Week:
                DateTime weekStart = WeekStart(_day);
                return (weekStart, weekStart.AddDays(7));
            case AgendaMode.Month:
                DateTime gridStart = WeekStart(new DateTime(_day.Year, _day.Month, 1));
                return (gridStart, gridStart.AddDays(42));
            default:
                return (_day, _day.AddDays(1));
        }
    }

    private static DateTime WeekStart(DateTime day)
    {
        int offset = (7 + (day.DayOfWeek - s_weekCulture.DateTimeFormat.FirstDayOfWeek)) % 7;
        return day.Date.AddDays(-offset);
    }

    // ---- Reading ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Appointments of the period, only those of this schedule: the services are read again at every read, a service added or
    /// moved to another category in the Admin is sorted from the next read.
    /// </summary>
    private Task LoadAsync() => RunAsync(async () =>
    {
        (DateTime from, DateTime to) = Range();
        (Timestamp start, Timestamp end) = await AgendaDays.WindowAsync(Screen, from, to);
        Task<ListAppointmentsResponse> listing = _core.AppointmentsAsync(start, end);
        List<Product> bookable = await ServiceFamilies.BookableAsync(Screen);
        ListAppointmentsResponse found = await listing;
        HashSet<string> mine = [.. bookable.Where(p => _family.Holds(p)).Select(p => p.ProductId)];
        HashSet<string> others = [.. bookable.Where(p => !_family.Holds(p)).Select(p => p.ProductId)];
        // Walks: their services only. Salon: everything but the walks (a service removed from the catalogue stays there).
        _appointments = [.. found.Items.Where(a => Walks ? mine.Contains(a.ServiceProductId) : !others.Contains(a.ServiceProductId))];
        if (_appointments.All(a => a.AppointmentId != _chosen)) _chosen = null;
        _photos = await PetPhotos.OfDocumentsAsync(Screen, _appointments.Select(a => a.SubjectDocumentId));
        _shownMode = Mode;
        _shownDay = _day;
        Render();
    });

    // ---- Display ---------------------------------------------------------------------------------------------------------

    /// <summary>The view of the last successful read, the period as title, the selected appointment and its gestures.</summary>
    private void Render()
    {
        AgendaMode mode = _shownMode ?? AgendaMode.Week;
        DayMode.IsChecked = mode == AgendaMode.Day;
        WeekMode.IsChecked = mode == AgendaMode.Week;
        MonthMode.IsChecked = mode == AgendaMode.Month;
        ListMode.IsChecked = mode == AgendaMode.List;
        RangeText.Text = mode switch
        {
            AgendaMode.Week => WeekLabel(WeekStart(_shownDay)),
            AgendaMode.Month => Capitalize(_shownDay.ToString("MMMM yyyy", DateCulture)),
            _ => Capitalize(Screen.Format.DateLabel(_shownDay)),
        };

        bool empty = mode is AgendaMode.List or AgendaMode.Day && _appointments.Count == 0;
        EmptyText.Text = Walks ? L("Aucune promenade sur cette période.", "No walks in this period.") : L("Aucun rendez-vous sur cette période.", "No appointments in this period.");
        EmptyText.IsVisible = empty;
        Week.IsVisible = mode == AgendaMode.Week;
        MonthPane.IsVisible = mode == AgendaMode.Month;
        DayPane.IsVisible = mode == AgendaMode.Day && !empty;
        ListPane.IsVisible = mode == AgendaMode.List && !empty;

        List<TeamMember> team = [.. _appointments.Where(a => !Dim(a) && !string.IsNullOrWhiteSpace(a.AssignedUserName))
            .GroupBy(a => a.AssignedUserName).OrderBy(g => g.Key, Lang.Names)
            .Select(g => new TeamMember(g.Key, MainShell.Initials(g.Key), g.Count()))];
        Team.ItemsSource = team;
        TeamBar.IsVisible = mode == AgendaMode.Week && team.Count > 0;

        switch (mode)
        {
            case AgendaMode.Week:
                DateTime start = WeekStart(_shownDay);
                Week.ItemsSource = Enumerable.Range(0, 7).Select(i => DayOf(start.AddDays(i), inMonth: true, compact: false)).ToList();
                break;
            case AgendaMode.Month:
                DateTime first = WeekStart(new DateTime(_shownDay.Year, _shownDay.Month, 1));
                MonthHead.ItemsSource = Enumerable.Range(0, 7).Select(i => Capitalize(first.AddDays(i).ToString("dddd", DateCulture))).ToList();
                Month.ItemsSource = Enumerable.Range(0, 42).Select(i => first.AddDays(i))
                    .Select(day => DayOf(day, inMonth: day.Month == _shownDay.Month, compact: true)).ToList();
                break;
            case AgendaMode.Day:
                if (!empty) DayHost.Content = BuildDay();
                break;
            default:
                List<AgendaCard> rows = [.. _appointments.OrderBy(a => a.StartsAt).Select(CardOf)];
                Rows.ItemsSource = rows;
                Rows.SelectedItem = rows.Find(r => r.Chosen);
                break;
        }
        RenderSelection();
    }

    /// <summary>
    /// A day: its cards in time order and, today, the « Maintenant » line in its place. In Month view, only the first ones, then
    /// « + 2 autre(s) ».
    /// </summary>
    private AgendaDay DayOf(DateTime day, bool inMonth, bool compact)
    {
        List<Appointment> appointments = [.. On(day)];
        List<object> items = [];
        bool nowShown = day != Today || compact;
        DateTime now = Now;
        foreach (Appointment appointment in compact ? appointments.Take(MonthShown) : appointments)
        {
            if (!nowShown && AgendaDays.Local(Screen, appointment.StartsAt) > now)
            {
                nowShown = true;
                items.Add(NowLine());
            }
            items.Add(CardOf(appointment));
        }
        if (!nowShown && appointments.Count > 0) items.Add(NowLine());
        string? more = compact && appointments.Count > MonthShown
            ? string.Create(DateCulture, $"+ {appointments.Count - MonthShown} {L("autre(s)", "more")}")
            : null;
        return new AgendaDay(day, day.Day.ToString(DateCulture), Capitalize(day.ToString("dddd", DateCulture)), Load(appointments),
            L("Ajouter", "Add"), L("Voir la journée", "View the day"), day == Today, !inMonth, items, more);
    }

    private NowMarker NowLine() => new(L("Maintenant, ", "Now, ") + Screen.Format.TimeLabel(Timestamp.FromDateTime(DateTime.UtcNow)));

    private AgendaCard CardOf(Appointment appointment)
    {
        string customer = CustomerName(appointment);
        bool pet = !string.IsNullOrWhiteSpace(appointment.SubjectLabel);
        string name = pet ? appointment.SubjectLabel : customer;
        string with = FirstName(appointment.AssignedUserName);
        string time = $"{Screen.Format.TimeLabel(appointment.StartsAt)} {L("à", "to")} {Screen.Format.TimeLabel(appointment.EndsAt)}";
        string customerLine = pet ? $"{customer} - {appointment.SubjectLabel}" : customer;
        string? held = ReservationLabel(appointment);
        return new AgendaCard(
            appointment, name, pet ? customer : null, appointment.ServiceName,
            with.Length > 0 ? appointment.ServiceName + L(" avec ", " with ") + with : appointment.ServiceName,
            time,
            $"{Screen.Format.TimeLabel(appointment.StartsAt)} {(Walks && pet ? appointment.SubjectLabel : appointment.ServiceName)}",
            StatusLabel(appointment) ?? L("À venir", "Upcoming"),
            appointment.Status switch
            {
                AppointmentStatus.Completed => "check",
                AppointmentStatus.InProgress => "arrive",
                AppointmentStatus.Cancelled or AppointmentStatus.NoShow => "annule",
                _ => "horloge",
            },
            held, _photos.GetValueOrDefault(appointment.SubjectDocumentId),
            string.IsNullOrWhiteSpace(appointment.AssignedUserName) ? null : MainShell.Initials(appointment.AssignedUserName),
            customerLine, appointment.AssignedUserName,
            $"{appointment.ServiceName}\n{customerLine}\n{appointment.AssignedUserName}" + (held is null ? string.Empty : "\n" + held),
            appointment.Status == AppointmentStatus.InProgress, appointment.Status == AppointmentStatus.Completed, Dim(appointment),
            appointment.AppointmentId == _chosen);
    }

    /// <summary>
    /// Day view: one row per employee, time on the horizontal axis (one column per five minutes); gaps in the schedule stand
    /// out. Touching a free spot on a row opens booking at that time, with that employee.
    /// </summary>
    private Grid BuildDay()
    {
        DateTime day = _shownDay.Date;
        int MinuteOf(Timestamp at) => (int)Math.Clamp((AgendaDays.Local(Screen, at) - day).Ticks / TimeSpan.TicksPerMinute, 0, 24 * 60);

        int firstHour = Math.Min(8, _appointments.Min(a => MinuteOf(a.StartsAt)) / 60);
        int lastHour = Math.Max(18, (_appointments.Max(a => MinuteOf(a.EndsAt)) + 59) / 60);
        int hours = lastHour - firstHour;
        int slots = hours * 12;
        int firstMinute = firstHour * 60;

        Grid view = new() { ColumnDefinitions = new ColumnDefinitions("130,*"), ColumnSpacing = 10, RowSpacing = 8 };
        view.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Grid hourRow = new();
        for (int hour = 0; hour < hours; hour++)
        {
            hourRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            TextBlock label = new() { Text = string.Create(DateCulture, $"{firstHour + hour:00}:00"), Classes = { "muted" }, FontSize = 12 };
            Grid.SetColumn(label, hour);
            hourRow.Children.Add(label);
        }
        Grid.SetColumn(hourRow, 1);
        view.Children.Add(hourRow);

        int row = 1;
        foreach (IGrouping<string, Appointment> employee in _appointments.GroupBy(a => a.AssignedUserName).OrderBy(g => g.Key, Lang.Names))
        {
            view.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            TextBlock name = new() { Text = employee.Key, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(name, row);
            view.Children.Add(name);

            Grid lane = new() { Background = Brushes.Transparent };
            for (int slot = 0; slot < slots; slot++) lane.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            foreach (Appointment appointment in employee)
            {
                int start = Math.Clamp((MinuteOf(appointment.StartsAt) - firstMinute) / 5, 0, slots - 1);
                int end = Math.Clamp((MinuteOf(appointment.EndsAt) - firstMinute) / 5, start + 1, slots);
                AgendaCard card = CardOf(appointment);
                Button button = new()
                {
                    DataContext = card,
                    Classes = { "mini" },
                    Margin = new Avalonia.Thickness(1, 6),
                    VerticalAlignment = VerticalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Top,
                    Content = new TextBlock { Text = $"{card.Short}\n{card.CustomerLine}", TextWrapping = TextWrapping.Wrap },
                };
                button.Classes.Set("here", card.Here);
                button.Classes.Set("dim", card.Dim);
                ToolTip.SetTip(button, card.Tooltip);
                button.Click += OnCard;
                Grid.SetColumn(button, start);
                Grid.SetColumnSpan(button, end - start);
                lane.Children.Add(button);
            }
            string userId = employee.First().AssignedUserId;
            Border track = new() { Classes = { "lane" }, Child = lane };
            ToolTip.SetTip(track, Walks ? L("Toucher une place libre : promenade à cette heure", "Tap a free slot: walk at that time")
                : L("Toucher une place libre : rendez-vous à cette heure", "Tap a free slot: appointment at that time"));
            track.PointerPressed += async (_, e) =>
            {
                if (e.Source is Control source && source.FindAncestorOfType<Button>(includeSelf: true) is not null) return;
                double width = lane.Bounds.Width;
                if (width <= 0) return;
                int minute = (int)(e.GetPosition(lane).X / width * (hours * 60));
                await BookAsync(day.AddMinutes(firstMinute + (minute / TapMinutes * TapMinutes)), userId);
            };
            Grid.SetRow(track, row);
            Grid.SetColumn(track, 1);
            view.Children.Add(track);
            row++;
        }
        return view;
    }

    // ---- Choosing an appointment and its gestures ------------------------------------------------------------------------

    private void OnCard(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not AgendaCard card) return;
        Choose(card.Appointment.AppointmentId);
    }

    private void OnRowSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (Rows.SelectedItem is AgendaCard card && card.Appointment.AppointmentId != _chosen) Choose(card.Appointment.AppointmentId);
    }

    private void Choose(string appointmentId)
    {
        _chosen = appointmentId;
        _moreFor = null;
        Render();
    }

    private void OnCloseSelection(object? sender, RoutedEventArgs e)
    {
        _chosen = null;
        Render();
    }

    /// <summary>The bottom bar: the selected appointment spelled out and its gestures; No-show and Cancel behind « Autres ».</summary>
    private void RenderSelection()
    {
        Appointment? chosen = _appointments.Find(a => a.AppointmentId == _chosen);
        SelectionBar.IsVisible = chosen is not null;
        SelectionActions.Children.Clear();
        if (chosen is null) return;
        AgendaCard card = CardOf(chosen);
        SelectionText.Text = $"{card.Time}   {chosen.ServiceName}   {card.CustomerLine}   {chosen.AssignedUserName}"
            + (StatusLabel(chosen) is { } state ? "   " + state : string.Empty)
            + (card.Held is { } held ? "   " + held : string.Empty);
        List<AgendaAction> actions = Actions(chosen);
        if (actions.Count == 0)
        {
            SelectionActions.Children.Add(new TextBlock
            {
                Text = Walks ? L("Aucune action pour cette promenade.", "No action for this walk.") : L("Aucune action pour ce rendez-vous.", "No action for this appointment."),
                Classes = { "muted" },
            });
            return;
        }
        bool open = _moreFor == chosen.AppointmentId;
        foreach (AgendaAction action in actions.Where(a => !a.Rare || open))
        {
            Button button = new() { Content = action.Label };
            button.Classes.Set("primary", action.Main);
            button.Classes.Set("danger", action.Rare);
            // The button stays greyed out during the gesture: a second touch does not start it again.
            button.Click += async (_, _) =>
            {
                button.IsEnabled = false;
                try
                {
                    await action.Run();
                }
                finally
                {
                    button.IsEnabled = true;
                }
            };
            SelectionActions.Children.Add(button);
        }
        if (actions.Any(a => a.Rare))
        {
            Button more = new() { Content = open ? L("Moins", "Less") : L("Autres", "More"), Classes = { "ghost" } };
            more.Click += (_, _) =>
            {
                _moreFor = open ? null : chosen.AppointmentId;
                RenderSelection();
            };
            SelectionActions.Children.Add(more);
        }
    }

    /// <summary>
    /// What can be done with the appointment. Take payment from the reservation on (the sale completes it), or resume the
    /// reservation that holds it; cancel and no-show take it out of the agenda, are confirmed, and a cancelled or no-show
    /// appointment can be restored. Held by a reservation, it is cancelled with it (customer file).
    /// </summary>
    private List<AgendaAction> Actions(Appointment appointment)
    {
        List<AgendaAction> actions = [];
        bool reserved = appointment.ReservationNumber.Length > 0;
        string customer = CustomerLine(appointment);
        string start = Screen.Format.TimeLabel(appointment.StartsAt);
        if (appointment.Status is AppointmentStatus.Booked or AppointmentStatus.Confirmed or AppointmentStatus.InProgress)
        {
            // Walk not started yet: the expected gesture is Left (first, highlighted); taking payment in advance stays offered.
            bool walkNotGone = Walks && !reserved && appointment.Status is AppointmentStatus.Booked or AppointmentStatus.Confirmed;
            if (walkNotGone)
            {
                actions.Add(new(L("Parti", "Left"), Main: true, Rare: false, () => SetStatusAsync(appointment, AppointmentStatus.InProgress)));
            }
            string checkOut = Walks && appointment.Status == AppointmentStatus.InProgress ? L("Revenu, encaisser", "Back, check out") : L("Encaisser", "Check out");
            actions.Add(new(reserved ? L("Reprendre la réservation", "Resume the reservation") : checkOut, Main: !walkNotGone, Rare: false, () => CashOutAsync(appointment)));
        }
        if (appointment.Status is AppointmentStatus.Booked or AppointmentStatus.Confirmed)
        {
            if (!Walks)
            {
                actions.Add(new(L("Arrivé", "Arrived"), Main: false, Rare: false, () => SetStatusAsync(appointment, AppointmentStatus.InProgress)));
            }
            else if (reserved)
            {
                actions.Add(new(L("Parti", "Left"), Main: false, Rare: false, () => SetStatusAsync(appointment, AppointmentStatus.InProgress)));
            }
            actions.Add(new(Walks ? L("Chien absent", "Dog not there") : L("Absent", "No-show"), Main: false, Rare: true, () => ConfirmStatusAsync(appointment, AppointmentStatus.NoShow,
                Walks
                    ? L($"Noter le chien de {customer} absent à la promenade de {start} ?", $"Mark the dog of {customer} as not there for the {start} walk?")
                    : L($"Noter {customer} absent au rendez-vous de {start} ?", $"Mark {customer} as a no-show for the {start} appointment?"),
                L("Noter absent", "Mark no-show"))));
            if (!reserved)
            {
                string cancel = Walks ? L("Annuler la promenade", "Cancel the walk") : L("Annuler le rendez-vous", "Cancel the appointment");
                actions.Add(new(cancel, Main: false, Rare: true, () => ConfirmStatusAsync(appointment, AppointmentStatus.Cancelled,
                    Walks
                        ? L($"Annuler la promenade de {customer} à {start} ?", $"Cancel the {start} walk of {customer}?")
                        : L($"Annuler le rendez-vous de {customer} à {start} ?", $"Cancel the {start} appointment of {customer}?"),
                    cancel)));
            }
        }
        if (appointment.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
        {
            actions.Add(new(L("Rétablir", "Restore"), Main: false, Rare: false, () => SetStatusAsync(appointment, AppointmentStatus.Booked)));
        }
        return actions;
    }

    /// <summary>
    /// A service reserved for a group of employees can only be paid through that group (the sale would refuse it): we say so
    /// here rather than moving to a sale that fails.
    /// </summary>
    private Task CashOutAsync(Appointment appointment) => RunAsync(async () =>
    {
        SaleSellableResponse check = await _core.CheckSellableAsync(appointment.ServiceProductId);
        if (!check.Sellable)
        {
            ShowError(check.RefusalCode != NotQualified && Screen.Refusals.Of(check.RefusalCode) is { } refused
                ? refused
                : L($"{appointment.ServiceName} s'encaisse par un employé qualifié pour ce service, comme {appointment.AssignedUserName}. Touchez Pause (en haut, ou dans Menu), puis connectez {appointment.AssignedUserName} pour l'encaisser.",
                    $"{appointment.ServiceName} is checked out by an employee qualified for this service, such as {appointment.AssignedUserName}. Tap Pause (at the top, or in Menu), then sign in {appointment.AssignedUserName} to check it out."));
            return;
        }
        await _cashOut(appointment);
    });

    private async Task ConfirmStatusAsync(Appointment appointment, AppointmentStatus status, string question, string confirm)
    {
        if (Shell is not { } shell) return;
        if (await shell.ConfirmAsync(Walks ? L("Promenade", "Walk") : L("Rendez-vous", "Appointment"), question, confirm,
                Walks ? L("Garder la promenade", "Keep the walk") : L("Garder le rendez-vous", "Keep the appointment"), danger: true))
        {
            await SetStatusAsync(appointment, status);
        }
    }

    /// <summary>A restore puts the appointment back to booked; the post signs the change with its shift holder.</summary>
    private Task SetStatusAsync(Appointment appointment, AppointmentStatus status) => RunAsync(async () =>
    {
        await _core.SetStatusAsync(appointment.AppointmentId, status);
        await LoadAsync();
    });

    // ---- Booking ---------------------------------------------------------------------------------------------------------

    private async void OnNew(object? sender, RoutedEventArgs e) => await BookAsync(null, null);

    /// <summary>« Ajouter » under a day, or a touched day of the month.</summary>
    private async void OnAddOnDay(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not AgendaDay day) return;
        if (await BookingDialog.ShowAsync(Context, day.Date, family: _family) is { } booked) await GoToAsync(booked);
    }

    /// <summary>A touched day of the month: its day, per employee.</summary>
    private async void OnMonthDay(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not AgendaDay day) return;
        Mode = AgendaMode.Day;
        await GoToAsync(day.Date);
    }

    /// <param name="at">Time touched in the Day view; null = the New appointment button.</param>
    /// <param name="userId">Employee of this row (<c>assigned_user_id</c>); null = any.</param>
    private async Task BookAsync(DateTime? at, string? userId)
    {
        if (await BookingDialog.ShowAsync(Context, _day, at, userId, _family) is { } booked) await GoToAsync(booked);
    }

    // ---- Texts -----------------------------------------------------------------------------------------------------------

    private IEnumerable<Appointment> On(DateTime day)
        => _appointments.Where(a => AgendaDays.Local(Screen, a.StartsAt).Date == day.Date).OrderBy(a => a.StartsAt);

    private string WeekLabel(DateTime start)
    {
        DateTime end = start.AddDays(6);
        if (Lang.IsEnglish)
        {
            return start.Month == end.Month
                ? string.Create(DateCulture, $"Week of {start.ToString("MMMM", DateCulture)} {start.Day} to {end.Day}, {end.Year}")
                : $"Week of {start.ToString("MMMM d", DateCulture)} to {end.ToString("MMMM d, yyyy", DateCulture)}";
        }
        return start.Month == end.Month
            ? string.Create(DateCulture, $"Semaine du {start.Day} au {end.Day} {end.ToString("MMMM yyyy", DateCulture)}")
            : $"Semaine du {start.ToString("d MMMM", DateCulture)} au {end.ToString("d MMMM yyyy", DateCulture)}";
    }

    /// <summary>A day's load: « 3 rendez-vous, 3 h 35 » (cancelled and no-shows excluded); « Libre » without appointments.</summary>
    private string Load(List<Appointment> appointments)
    {
        List<Appointment> held = [.. appointments.Where(a => !Dim(a))];
        if (held.Count == 0) return L("Libre", "Free");
        TimeSpan time = TimeSpan.FromTicks(held.Sum(a => Math.Max(0, (a.EndsAt.ToDateTime() - a.StartsAt.ToDateTime()).Ticks)));
        string what = Walks
            ? held.Count == 1 ? L("1 promenade", "1 walk") : string.Create(DateCulture, $"{held.Count} {L("promenades", "walks")}")
            : held.Count == 1 ? L("1 rendez-vous", "1 appointment") : string.Create(DateCulture, $"{held.Count} {L("rendez-vous", "appointments")}");
        int hours = (int)time.TotalHours;
        string length = Lang.IsEnglish
            ? time.Minutes == 0 ? string.Create(DateCulture, $"{hours}h") : string.Create(DateCulture, $"{hours}h {time.Minutes:00}m")
            : time.Minutes == 0 ? string.Create(DateCulture, $"{hours}\u00A0h") : string.Create(DateCulture, $"{hours}\u00A0h\u00A0{time.Minutes:00}");
        return $"{what}, {length}";
    }

    private string CustomerName(Appointment appointment)
        => !string.IsNullOrWhiteSpace(appointment.MemberDisplayName) ? appointment.MemberDisplayName
            : !string.IsNullOrWhiteSpace(appointment.CustomerName) ? appointment.CustomerName
            : L("Client de passage", "Walk-in customer");

    /// <summary>Customer, followed by the animal when the appointment targets one: « Alice Tremblay - Rex ».</summary>
    private string CustomerLine(Appointment appointment)
        => string.IsNullOrWhiteSpace(appointment.SubjectLabel) ? CustomerName(appointment) : $"{CustomerName(appointment)} - {appointment.SubjectLabel}";

    private static string FirstName(string name) => name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;

    /// <summary>The appointment's written state (colour alone cannot be read); null for an upcoming appointment.</summary>
    private string? StatusLabel(Appointment appointment) => appointment.Status switch
    {
        AppointmentStatus.InProgress => Walks ? L("En promenade", "Out walking") : L("Arrivé", "Arrived"),
        AppointmentStatus.Completed => L("Terminé", "Done"),
        AppointmentStatus.Cancelled => L("Annulé", "Cancelled"),
        AppointmentStatus.NoShow => L("Absent", "No-show"),
        _ => null,
    };

    /// <summary>Cancelled or no-show: the card fades.</summary>
    private static bool Dim(Appointment appointment) => appointment.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow;

    /// <summary>Reservation that holds the appointment: « Réservé RV5000123, reste 55,00 $ »; null without an open reservation.</summary>
    private string? ReservationLabel(Appointment appointment)
    {
        if (appointment.ReservationNumber.Length == 0) return null;
        string left = Screen.Format.Money(appointment.ReservationBalanceDue);
        return L($"Réservé {appointment.ReservationNumber}, reste {left}", $"Reserved {appointment.ReservationNumber}, {left} left");
    }

    private string Capitalize(string text) => text.Length == 0 ? text : char.ToUpper(text[0], DateCulture) + text[1..];

    // ---- Notices ---------------------------------------------------------------------------------------------------------

    private void ShowError(string message)
    {
        BannerText.Text = message;
        Banner.IsVisible = true;
    }

    /// <summary>A refusal from the post is told in the banner, in the post's language; any other error goes up.</summary>
    private async Task RunAsync(Func<Task> action)
    {
        Banner.IsVisible = false;
        try
        {
            await action();
        }
        catch (RpcException ex)
        {
            ShowError(Screen.Explain(ex));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _refresh.Stop();
        base.Dispose(disposing);
    }
}
