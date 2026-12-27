using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;
using StatusCode = Grpc.Core.StatusCode;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Booking an appointment through the contract: bookable services of the schedule (<see cref="ServiceFamilies"/>), free
/// slots computed by the post (<c>AppointmentService.GetAvailability</c>), customer searched by typing
/// (<c>SearchMembers</c>) or chosen in the customer files, their animal, then <c>CreateAppointment</c>. Returns the booked
/// day, in the post's time.
/// </summary>
[SignedInPage]
public partial class BookingDialog : PosDialog
{
    private const int MatchesShown = 8;

    /// <summary>The customer's animal offered for the appointment, and its alerts (aggressive, allergies...).</summary>
    private sealed record PetChoice(Guid Id, string Label, string? Alerts)
    {
        public override string ToString() => Label;
    }

    private readonly ServiceFamily _family;
    private readonly DateTime _day;
    private List<Product> _services = [];
    private List<PetChoice> _pets = [];
    private List<CustomerChoice> _matches = [];
    private AvailableSlot? _slot;

    /// <summary>The customer file chosen; typing another name forgets it.</summary>
    private CustomerChoice? _customer;

    /// <summary>Time and employee of the cell touched in the Day view: the first slot that fits is offered.</summary>
    private DateTime? _wantedAt;
    private readonly string? _wantedUserId;

    /// <summary>Numbers of the latest reads: an outdated answer (another service, another day, next keystroke) is not shown.</summary>
    private int _slotsRequest;
    private int _customerRequest;

    /// <summary>The day whose slots are read or shown: the calendar tells of a day written by the dialog too.</summary>
    private DateTime? _slotsDay;

    /// <summary>Every call this dialog makes to the POS core (BookingDialog.Core.cs).</summary>
    private readonly BookingCore _core;

    private BookingDialog(PosContext context, DateTime day, DateTime? at, string? userId, ServiceFamily family) : base(context)
    {
        _core = new BookingCore(context.Screen);
        InitializeComponent();
        _family = family;
        _day = day.Date;
        _wantedAt = at;
        _wantedUserId = userId;
        Title = family == ServiceFamily.Walks ? L("Nouvelle promenade", "New walk") : L("Nouveau rendez-vous", "New appointment");
        ServiceLabel.Text = L("Service", "Service");
        DayLabel.Text = L("Journée", "Day");
        CustomerLabel.Text = L("Client", "Customer");
        PhoneLabel.Text = L("Téléphone", "Phone");
        CustomerName.PlaceholderText = L("Nom ou téléphone", "Name or phone");
        PickCustomerText.Text = L("Chercher un dossier client", "Find a customer file");
        PetLabel.Text = L("Animal", "Pet");
        NewPetText.Text = L("Nouvel animal", "New pet");
        NewPetButton.IsEnabled = Screen.Can(PetsExtension.Permissions.EditPets);
        NotesLabel.Text = L("Note (particularités)", "Note (special needs)");
        SlotsLabel.Text = L("Créneaux libres", "Free time slots");
        Day.SelectedDate = _day;
        FirstField = CustomerName;
        SetFooter(L("Réserver", "Book"), ConfirmAsync);
    }

    /// <summary>
    /// Booked day; null if the dialog is closed without booking. <paramref name="customer"/> and <paramref name="pet"/> already
    /// chosen (customer file); <paramref name="at"/> and <paramref name="userId"/>: the cell touched in the Day view.
    /// </summary>
    public static async Task<DateTime?> ShowAsync(PosContext context, DateTime day, DateTime? at = null, string? userId = null,
        ServiceFamily family = ServiceFamily.Grooming, CustomerChoice? customer = null, Guid? pet = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        BookingDialog dialog = new(context, day, at, userId, family);
        if (customer is not null) await dialog.SetCustomerAsync(customer, pet);
        await dialog.LoadServicesAsync();
        return await context.ShowDialogAsync<DateTime?>(dialog);
    }

    // ---- Service, day and slots ------------------------------------------------------------------------------------------

    private async Task LoadServicesAsync()
    {
        try
        {
            _services = [.. (await ServiceFamilies.BookableAsync(Screen)).Where(p => _family.Holds(p))];
            Service.ItemsSource = _services.Select(s => s.DisplayName).ToList();
            if (_services.Count > 0) Service.SelectedIndex = 0;
            else Hint(L("Aucun service réservable n'est configuré.", "No bookable service is set up."));
        }
        catch (RpcException ex)
        {
            Hint(Screen.Explain(ex));
        }
    }

    private Product? ChosenService => Service.SelectedIndex >= 0 && Service.SelectedIndex < _services.Count ? _services[Service.SelectedIndex] : null;

    private async void OnServiceChanged(object? sender, SelectionChangedEventArgs e) => await LoadSlotsAsync();

    private async void OnDayChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (Day.SelectedDate?.Date != _slotsDay) await LoadSlotsAsync();
    }

    /// <summary>
    /// Free slots of the service that day. Day full or over: the next free day of the week is offered, without searching
    /// further.
    /// </summary>
    private async Task LoadSlotsAsync()
    {
        int request = ++_slotsRequest;
        _slot = null;
        Slots.Children.Clear();
        Hint(null);
        // Nothing shown yet: the same day picked again after the calendar was cleared reads its slots.
        _slotsDay = null;
        if (ChosenService is not { } service || Day.SelectedDate is not { } picked) return;
        DateTime date = picked.Date;
        _slotsDay = date;
        try
        {
            (Timestamp from, Timestamp to) = await AgendaDays.WindowAsync(Screen, date, date.AddDays(1));
            GetAvailabilityResponse availability = await _core.AvailabilityAsync(service.ProductId, from, to);
            if (request != _slotsRequest) return;
            if (availability.Slots.Count == 0)
            {
                IReadOnlyList<AvailableSlot> later = await NextFreeDayAsync(service, date);
                if (later.Count > 0 && request == _slotsRequest)
                {
                    DateTime next = AgendaDays.Local(Screen, later[0].StartsAt).Date;
                    _slotsDay = next;
                    Day.SelectedDate = next;
                    ShowSlots(later);
                    Hint(L($"Plus de créneau le {Screen.Format.DateLabel(date)} : voici le prochain jour libre.",
                        $"No time left on {Screen.Format.DateLabel(date)}: here is the next free day."));
                    return;
                }
                if (request == _slotsRequest) Hint(NoSlot);
                return;
            }
            ShowSlots(availability.Slots);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            if (request == _slotsRequest) Hint(NoSlot);
        }
        catch (RpcException ex)
        {
            if (request == _slotsRequest) Hint(Screen.Explain(ex));
        }
    }

    private string NoSlot => L("Aucun créneau libre : vérifiez l'horaire des employés qualifiés.", "No free time slot: check the schedule of the qualified employees.");

    /// <summary>The slots of the first day of the following week that has some; empty when the week is full.</summary>
    private async Task<IReadOnlyList<AvailableSlot>> NextFreeDayAsync(Product service, DateTime after)
    {
        (Timestamp from, Timestamp to) = await AgendaDays.WindowAsync(Screen, after.AddDays(1), after.AddDays(8));
        GetAvailabilityResponse week = await _core.AvailabilityAsync(service.ProductId, from, to);
        return week.Slots.GroupBy(s => AgendaDays.Local(Screen, s.StartsAt).Date).MinBy(day => day.Key)?.ToList() ?? [];
    }

    /// <summary>One button per slot (time and employee); the cell touched in the Day view already picks the first that fits.</summary>
    private void ShowSlots(IEnumerable<AvailableSlot> slots)
    {
        AvailableSlot? wanted = null;
        foreach (AvailableSlot slot in slots)
        {
            Button button = new()
            {
                Classes = { "slot" },
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = Screen.Format.TimeLabel(slot.StartsAt), FontWeight = Avalonia.Media.FontWeight.Bold },
                        new TextBlock { Text = slot.UserName, Classes = { "muted" }, FontSize = 12 },
                    },
                },
                Tag = slot,
            };
            button.Click += (_, _) =>
            {
                _wantedAt = null;
                Choose(button);
            };
            Slots.Children.Add(button);
            if (wanted is null && _wantedAt is { } at && (_wantedUserId is null || slot.UserId == _wantedUserId) && AgendaDays.Local(Screen, slot.StartsAt) >= at)
            {
                wanted = slot;
                Choose(button);
                button.BringIntoView();
            }
        }
    }

    private void Choose(Button chosen)
    {
        _slot = chosen.Tag as AvailableSlot;
        foreach (Button button in Slots.Children.OfType<Button>()) button.Classes.Set("selected", ReferenceEquals(button, chosen));
        ClearError();
    }

    private void Hint(string? text)
    {
        SlotsHint.Text = text;
        SlotsHint.IsVisible = !string.IsNullOrEmpty(text);
    }

    // ---- Customer --------------------------------------------------------------------------------------------------------

    /// <summary>Typing searches the customer files (name, phone...) once the cashier pauses briefly; it forgets the chosen file.</summary>
    private async void OnCustomerTyped(object? sender, TextChangedEventArgs e)
    {
        // The notice of a change arrives after the change: a name written by the choice of a file is known by its text.
        if (_customer is { } chosen && CustomerName.Text == chosen.DisplayName) return;
        int request = ++_customerRequest;
        if (_customer is not null)
        {
            _customer = null;
            ShowPets([], null);
        }
        string text = (CustomerName.Text ?? string.Empty).Trim();
        if (text.Length < 2)
        {
            Matches.IsVisible = false;
            return;
        }
        await Task.Delay(250);
        if (request == _customerRequest) await SearchCustomersAsync(request, text);
    }

    private async Task SearchCustomersAsync(int request, string text)
    {
        try
        {
            SearchMembersResponse found = await _core.SearchCustomersAsync(text, MatchesShown);
            if (request != _customerRequest) return;
            _matches = [.. found.Items.Take(MatchesShown).Select(CustomerChoice.From)];
            Matches.ItemsSource = _matches.Select(m => m.Phone is null ? m.DisplayName : $"{m.DisplayName}   {m.Phone}").ToList();
            Matches.IsVisible = _matches.Count > 0;
        }
        catch (RpcException ex)
        {
            if (request == _customerRequest) Hint(Screen.Explain(ex));
        }
    }

    /// <summary>Enter in the Customer field: the first file found, without sending the booking.</summary>
    private async void OnCustomerKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _customer is not null) return;
        e.Handled = true;
        string text = (CustomerName.Text ?? string.Empty).Trim();
        if (text.Length < 2) return;
        if (!Matches.IsVisible) await SearchCustomersAsync(++_customerRequest, text);
        if (_matches.Count > 0) await SetCustomerAsync(_matches[0], null);
    }

    private async void OnMatchTapped(object? sender, TappedEventArgs e)
    {
        if (Matches.SelectedIndex >= 0 && Matches.SelectedIndex < _matches.Count) await SetCustomerAsync(_matches[Matches.SelectedIndex], null);
    }

    private async void OnPickCustomer(object? sender, RoutedEventArgs e)
    {
        if (await CustomerPickerDialog.ShowAsync(Context, L("Client du rendez-vous", "Appointment customer")) is { } choice) await SetCustomerAsync(choice, null);
    }

    private async Task SetCustomerAsync(CustomerChoice customer, Guid? pet)
    {
        _customerRequest++;
        _customer = customer;
        CustomerName.Text = customer.DisplayName;
        CustomerPhone.Text = customer.Phone ?? string.Empty;
        Matches.IsVisible = false;
        await LoadPetsAsync(pet);
        Pet.Focus();
    }

    // ---- Animal ----------------------------------------------------------------------------------------------------------

    /// <summary>The customer's active animals; the one asked for, or the only one, is already chosen.</summary>
    private async Task LoadPetsAsync(Guid? select)
    {
        if (_customer?.Id is not { } member)
        {
            ShowPets([], null);
            return;
        }
        try
        {
            PetReference reference = await PetReference.LoadAsync(Screen, Lang);
            List<PetView> pets = await PetReference.PetsOfAsync(Screen, member, includeInactive: false);
            ShowPets([.. pets.Where(p => p.Id is not null).Select(p => new PetChoice(p.Id!.Value,
                $"{p.Name} ({reference.Describe(p, Lang)})",
                p.Traits.Where(reference.IsAlert).Select(t => reference.LabelOf(t)).ToList() is { Count: > 0 } alerts
                    ? L("Attention : ", "Caution: ") + string.Join(", ", alerts)
                    : null))], select);
        }
        catch (RpcException ex)
        {
            Hint(Screen.Explain(ex));
        }
    }

    private void ShowPets(List<PetChoice> pets, Guid? select)
    {
        _pets = pets;
        Pet.ItemsSource = pets;
        Pet.SelectedItem = pets.Find(p => p.Id == select) ?? (pets.Count == 1 ? pets[0] : null);
        ShowAlerts();
    }

    private void OnPetChanged(object? sender, SelectionChangedEventArgs e) => ShowAlerts();

    private void ShowAlerts()
    {
        Alerts.Text = (Pet.SelectedItem as PetChoice)?.Alerts;
        Alerts.IsVisible = !string.IsNullOrEmpty(Alerts.Text);
    }

    private async void OnNewPet(object? sender, RoutedEventArgs e)
    {
        if (_customer is not { } owner)
        {
            Fail(L("Choisissez d'abord le dossier client.", "Choose the customer file first."));
            return;
        }
        try
        {
            if (await PetEditDialog.ShowAsync(Context, new PetView(), owner.Id) is { } created)
            {
                await LoadPetsAsync(ContractIds.TryGuid(created.DocumentId, out Guid id) ? id : null);
            }
        }
        catch (RpcException ex)
        {
            Fail(Screen.Explain(ex));
        }
    }

    // ---- Book ------------------------------------------------------------------------------------------------------------

    /// <summary>The appointment is created under a key chosen for this gesture; a refusal reads the slots again (taken in the meantime).</summary>
    private async Task ConfirmAsync()
    {
        if (ChosenService is not { } service)
        {
            Fail(L("Choisissez un service.", "Choose a service."));
            return;
        }
        if (_slot is not { } slot)
        {
            Fail(L("Touchez une heure dans Créneaux libres.", "Tap a time under Free time slots."));
            return;
        }
        try
        {
            BookingForm form = new(_customer?.Id, CustomerName.Text ?? string.Empty, CustomerPhone.Text ?? string.Empty, Notes.Text ?? string.Empty,
                (Pet.SelectedItem as PetChoice)?.Id);
            AppointmentResponse booked = await _core.BookAsync(service.ProductId, slot, form);
            Close(booked.Appointment?.StartsAt is { } startsAt ? AgendaDays.Local(Screen, startsAt).Date : _day);
        }
        catch (RpcException ex)
        {
            Refusal refusal = Refusal.Of(ex);
            if (!refusal.LinkDown && refusal.Code.Length > 0) await LoadSlotsAsync();
            Fail(Screen.Explain(ex));
        }
    }
}
