using SimplePetStore.Core;
using SimplePetStore.Forms;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using StillDeep.Shared.Access;

namespace SimplePetStore.Store;

/// <summary>
/// Booking: a service, a day, one of the free slots the register offers (time and employee), and the customer. The
/// register checks the slot again when booking: one taken meanwhile is refused.
/// </summary>
[SignedInPage]
internal sealed class BookingDialog : Form
{
    private readonly StillDeepPost _post;
    private readonly ComboBox _services = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, DisplayMember = nameof(Product.DisplayName) };
    private readonly DateTimePicker _day = new() { Format = DateTimePickerFormat.Long, Width = 260 };
    private readonly ListView _slots = Ui.List((Lang.T("Heure", "Time"), 90), (Lang.T("Employé", "Employee"), 200));
    private readonly Label _customer = new() { AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
    private readonly ComboBox _pets = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, DisplayMember = nameof(PetView.Name) };
    private readonly TextBox _notes = new() { Width = 300 };
    private Member? _chosen;
    private int _slotsAsked;

    private BookingDialog(StillDeepPost post, DateTime day)
    {
        _post = post;
        Text = Lang.T("Nouveau rendez-vous", "New appointment");
        Width = 560;
        Height = 520;
        StartPosition = FormStartPosition.CenterParent;
        _day.Value = day;

        TableLayoutPanel top = new() { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(8) };
        top.Controls.Add(new Label { Text = Lang.T("Service", "Service"), AutoSize = true });
        top.Controls.Add(_services);
        top.Controls.Add(new Label { Text = Lang.T("Jour", "Day"), AutoSize = true });
        top.Controls.Add(_day);
        top.Controls.Add(Ui.Button(Lang.T("Client…", "Customer…"), OnChooseCustomer));
        top.Controls.Add(_customer);
        top.Controls.Add(new Label { Text = Lang.T("Animal", "Pet"), AutoSize = true });
        top.Controls.Add(_pets);
        top.Controls.Add(new Label { Text = Lang.T("Notes", "Notes"), AutoSize = true });
        top.Controls.Add(_notes);
        top.Controls.Add(new Label { Text = Lang.T("Créneaux libres", "Free slots"), AutoSize = true });

        Button book = Ui.Button(Lang.T("Réserver", "Book"), OnBook);
        FlowLayoutPanel buttons = Ui.Row(book, new Button { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true });
        buttons.Dock = DockStyle.Bottom;
        Controls.Add(_slots);
        Controls.Add(top);
        Controls.Add(buttons);

        _services.SelectedIndexChanged += OnSlotsWanted;
        _day.ValueChanged += OnSlotsWanted;
        _customer.Text = "—";
    }

    /// <summary>The day of the appointment booked, or null when cancelled.</summary>
    public DateTime? BookedDay { get; private set; }

    public static DateTime? Book(IWin32Window? owner, StillDeepPost post, DateTime day)
    {
        using BookingDialog dialog = new(post, day);
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.BookedDay : null;
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await Ui.RunAsync(_post, null, async () => _services.DataSource = (await _post.Grooming.ServicesAsync()).ToList());
    }

    /// <summary>Free slots of the service on the day, read again when either changes.</summary>
    private async void OnSlotsWanted(object? sender, EventArgs e)
    {
        // The old slots go at once: a slot of the previous day or service must never be booked.
        _slots.Items.Clear();
        int asked = ++_slotsAsked;
        if (_services.SelectedItem is not Product service) return;
        await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<AvailableSlot> slots = await _post.Grooming.FreeSlotsAsync(service.ProductId, _day.Value.Date);
            if (asked != _slotsAsked) return; // a newer day or service was chosen meanwhile
            _slots.Items.Clear();
            foreach (AvailableSlot slot in slots) _slots.Items.Add(new ListViewItem([_post.Format.TimeLabel(slot.StartsAt), slot.UserName]) { Tag = slot });
            if (slots.Count == 0) _slots.Items.Add(new ListViewItem([Lang.T("Aucun", "None"), string.Empty]));
        });
    }

    /// <summary>The customer, then their pets (Pets records) to choose the one groomed.</summary>
    private async void OnChooseCustomer(object? sender, EventArgs e)
    {
        if (!Ui.Allowed<CustomerDialog>(_post) || CustomerDialog.Choose(this, _post) is not { } customer) return;
        _chosen = customer;
        _customer.Text = customer.DisplayName;
        _pets.DataSource = null;
        await Ui.RunAsync(_post, null, async () =>
        {
            List<PetView> pets = (await _post.Customers.PetsAsync(customer.MemberId)).ToList();
            // Another customer chosen meanwhile: their pets only, never the previous customer's.
            if (ReferenceEquals(_chosen, customer)) _pets.DataSource = pets;
        });
    }

    private async void OnBook(object? sender, EventArgs e)
    {
        if (_services.SelectedItem is not Product service || Ui.Selected<AvailableSlot>(_slots) is not { } slot) return;
        if (_chosen is not { } customer)
        {
            Ui.Info(Lang.T("Choisissez d'abord le client.", "Choose the customer first."));
            return;
        }
        await Ui.RunAsync(_post, sender as Control, async () =>
        {
            string petId = _pets.SelectedItem is PetView { Id: { } id } ? ContractIds.Text(id) : string.Empty;
            Appointment booked = await _post.Grooming.BookAsync(service.ProductId, slot, customer, petId, _notes.Text);
            BookedDay = _post.Format.Wall(booked.StartsAt).Date;
            DialogResult = DialogResult.OK;
        });
    }
}
