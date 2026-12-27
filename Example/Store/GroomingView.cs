using SimplePetStore.Core;
using SimplePetStore.Forms;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Store;

/// <summary>
/// The Grooming tab of the register: the appointments of a day, what can be done with the one selected (arrived, check
/// out, no-show, cancel) and booking a new one; a checked-out appointment goes to the register's cart.
/// The register decides which status change is allowed and refuses the others with a text.
/// </summary>
[SignedInPage]
internal sealed class GroomingView : UserControl
{
    private readonly StillDeepPost _post;
    private readonly DateTimePicker _day = new() { Format = DateTimePickerFormat.Long, Width = 260 };
    private int _loads;
    private readonly ListView _appointments = Ui.List((Lang.T("Heure", "Time"), 55), (Lang.T("Service", "Service"), 170),
        (Lang.T("Client", "Customer"), 140), (Lang.T("Animal", "Pet"), 80), (Lang.T("Employé", "Employee"), 110), (Lang.T("État", "Status"), 75),
        (Lang.T("Prix", "Price"), 75));
    private Transaction? _shownSale;

    public GroomingView(StillDeepPost post)
    {
        _post = post;
        FlowLayoutPanel top = Ui.Row(_day, Ui.Button(Lang.T("Aujourd'hui", "Today"), OnToday), Ui.Button(Lang.T("Actualiser", "Refresh"), OnRefresh),
            Ui.Button(Lang.T("Nouveau rendez-vous…", "New appointment…"), OnBook));
        FlowLayoutPanel bottom = Ui.Row(
            Ui.Button(Lang.T("Arrivé", "Arrived"), (s, _) => SetStatus(s, AppointmentStatus.InProgress, null)),
            Ui.Button(Lang.T("Encaisser", "Check out"), OnCheckOut),
            Ui.Button(Lang.T("Absent", "No-show"), (s, _) => SetStatus(s, AppointmentStatus.NoShow, Lang.T("Noter le client absent ?", "Mark the customer as a no-show?"))),
            Ui.Button(Lang.T("Annuler le rendez-vous", "Cancel the appointment"), (s, _) => SetStatus(s, AppointmentStatus.Cancelled, Lang.T("Annuler ce rendez-vous ?", "Cancel this appointment?"))),
            Ui.Button(Lang.T("Rétablir", "Restore"), (s, _) => SetStatus(s, AppointmentStatus.Booked, null)));
        bottom.Dock = DockStyle.Bottom;

        Panel agenda = new() { Dock = DockStyle.Fill };
        agenda.Controls.Add(_appointments);
        agenda.Controls.Add(top);
        agenda.Controls.Add(bottom);
        Controls.Add(agenda);

        _day.ValueChanged += OnRefresh;
        // A paid sale completes its appointment: the agenda reloads to show it.
        post.Sale.Changed += OnSaleChanged;
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await GoTodayAsync();
    }

    private async void OnToday(object? sender, EventArgs e) => await GoTodayAsync();

    /// <summary>Today for the store, which may differ from the machine's date (time zone of the post).</summary>
    private async Task GoTodayAsync()
    {
        DateTime today = DateTime.Today;
        await Ui.RunAsync(_post, null, async () => today = await _post.Grooming.TodayAsync());
        if (_day.Value.Date == today.Date) await LoadAsync();
        else _day.Value = today;
    }

    private async void OnRefresh(object? sender, EventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        // The rows of another day go at once, and a late answer for an older day is ignored: a gesture on a row
        // always acts on the day shown.
        int asked = ++_loads;
        _appointments.Items.Clear();
        await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<Appointment> appointments = await _post.Grooming.DayAsync(_day.Value.Date);
            if (asked != _loads) return;
            _appointments.BeginUpdate();
            _appointments.Items.Clear();
            foreach (Appointment a in appointments)
            {
                string customer = a.MemberDisplayName.Length > 0 ? a.MemberDisplayName : a.CustomerName;
                _appointments.Items.Add(new ListViewItem([_post.Format.TimeLabel(a.StartsAt), a.ServiceName, customer, a.SubjectLabel,
                    a.AssignedUserName, StatusText(a.Status), _post.Format.Money(a.Price)]) { Tag = a });
            }
            _appointments.EndUpdate();
        });
    }

    private static string StatusText(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Booked => Lang.T("Réservé", "Booked"),
        AppointmentStatus.Confirmed => Lang.T("Confirmé", "Confirmed"),
        AppointmentStatus.InProgress => Lang.T("Arrivé", "Arrived"),
        AppointmentStatus.Completed => Lang.T("Terminé", "Done"),
        AppointmentStatus.Cancelled => Lang.T("Annulé", "Cancelled"),
        AppointmentStatus.NoShow => Lang.T("Absent", "No-show"),
        _ => status.ToString(),
    };

    private async void SetStatus(object? sender, AppointmentStatus status, string? confirm)
    {
        if (Ui.Selected<Appointment>(_appointments) is not { } appointment) return;
        if (confirm is not null && !Ui.Confirm(confirm)) return;
        if (await Ui.RunAsync(_post, sender as Control, () => _post.Grooming.SetStatusAsync(appointment.AppointmentId, status))) await LoadAsync();
    }

    /// <summary>The appointment's service goes into the cart; it is then paid with the Pay button of the cart.</summary>
    private async void OnCheckOut(object? sender, EventArgs e)
    {
        if (Ui.Selected<Appointment>(_appointments) is { } appointment) await Ui.RunAsync(_post, sender as Control, () => _post.Grooming.CheckOutAsync(appointment));
    }

    private async void OnBook(object? sender, EventArgs e)
    {
        if (BookingDialog.Book(FindForm(), _post, _day.Value.Date) is { } day)
        {
            if (_day.Value.Date == day.Date) await LoadAsync();
            else _day.Value = day;
        }
    }

    private async void OnSaleChanged()
    {
        if (_post.Sale.LastSale is not { } sold || ReferenceEquals(sold, _shownSale)) return;
        _shownSale = sold;
        await LoadAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _post.Sale.Changed -= OnSaleChanged;
        base.Dispose(disposing);
    }
}
