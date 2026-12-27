using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>Item to rent: name, duration and price read from the engine.</summary>
public sealed record RentalOffer(Product Product, string Name, string Length, string Price, string RentText)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Name;
}

/// <summary>Return done, on screen: what must be given back, and its fees as long as they are not in the sale.</summary>
public sealed record ReturnCard(RentalReturnStep Step, string Text, bool FeesPending, string FeesText);

/// <summary>Row of the rentals list.</summary>
public sealed record RentalLine(Rental Rental, string Item, string Customer, string Phone, string Out, string Due, string Deposit,
    string Status, bool CanReturn, string ReturnText)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Item;
}

/// <summary>
/// Rentals, as the register's shop window (like Adoption): same cart, same payment, same receipt. Rent: the item, the
/// customer, then the due date and the deposit; the rental enters the shared cart through the Sale path
/// (<see cref="SaleView.RentAsync"/>). Return: the rentals (<c>ListRentals</c>) searched by customer, phone or item, or by
/// the scanned receipt; the return (<c>ReturnRental</c>) leaves its late fees to the engine, which enter the cart through
/// their fee items. No amount is computed here.
/// </summary>
public partial class RentalsPanel : PosView
{
    private const int PageSize = 200;

    private readonly RentalReturns _returns = new();
    private IDisposable? _scans;
    private RentalScope _scope = RentalScope.Current;
    private List<Rental> _rentals = [];

    /// <summary>Sale whose receipt was just scanned: only its rentals stay, until the next keystroke.</summary>
    private Guid? _scannedSale;
    private bool _returning;
    private bool _shown;
    private bool _busy;
    private int _load;

    /// <summary>Every call this panel makes to the POS core (RentalsPanel.Core.cs).</summary>
    private readonly RentalsCore _core;

    public RentalsPanel(PosContext context) : base(context)
    {
        _core = new RentalsCore(context.Screen, context.Cart);
        InitializeComponent();
        RentModeText.Text = L("Louer", "Rent");
        RentModeHint.Text = L("Article, client, durée", "Item, customer, length");
        ReturnModeText.Text = L("Retourner", "Return");
        ReturnModeHint.Text = L("Retrouver, constater, frais", "Find, check, fees");
        NoOffer.Text = L("Aucun article à louer au catalogue.", "No item to rent in the catalog.");
        SearchBox.PlaceholderText = L("Client, téléphone, article ou reçu", "Customer, phone, item or receipt");
        RentalsHead.Titles(L("Article", "Item"), L("Client", "Customer"), L("Téléphone", "Phone"), L("Sortie", "Out"),
            L("Retour prévu", "Due back"), L("Dépôt", "Deposit"), L("État", "Status"), string.Empty);
        foreach ((RentalScope scope, string label) in new[]
                 {
                     (RentalScope.Current, L("En cours", "Out")), (RentalScope.Upcoming, L("À venir", "Upcoming")),
                     (RentalScope.Overdue, L("En retard", "Overdue")), (RentalScope.Reserved, L("Réservées", "Reserved")),
                     (RentalScope.Returned, L("Retournées", "Returned")), (RentalScope.All, L("Toutes", "All")),
                 })
        {
            ToggleButton chip = new() { Content = label, Classes = { "chip" }, Tag = scope, IsChecked = scope == _scope };
            chip.Click += async (_, _) => await ChooseScopeAsync(scope);
            Scopes.Children.Add(chip);
        }
    }

    /// <summary>The tab's register (the same as the Sale): the rented item enters it, and so do late fees.</summary>
    public SaleView? Sale { get; set; }

    /// <summary>Tab shown: Rent reads its items again; Return waits for receipts and reads the list again.</summary>
    public override async Task ShownAsync()
    {
        _shown = true;
        await ShowModeAsync();
    }

    public override void Hidden()
    {
        _shown = false;
        _scans?.Dispose();
        _scans = null;
    }

    private async void OnRentMode(object? sender, RoutedEventArgs e) => await ChooseModeAsync(returning: false);

    private async void OnReturnMode(object? sender, RoutedEventArgs e) => await ChooseModeAsync(returning: true);

    private async Task ChooseModeAsync(bool returning)
    {
        RentMode.IsChecked = !returning;
        ReturnMode.IsChecked = returning;
        if (returning == _returning) return;
        _returning = returning;
        Banner.IsVisible = false;
        await ShowModeAsync();
    }

    /// <summary>Rent reads its items; Return waits for receipts (only there), takes its search's focus and reads the list again.</summary>
    private async Task ShowModeAsync()
    {
        RentPane.IsVisible = !_returning;
        ReturnPane.IsVisible = _returning;
        if (!_returning)
        {
            _scans?.Dispose();
            _scans = null;
            await RunAsync(ReadOffersAsync);
            return;
        }
        if (_shown) _scans ??= Screen.ExpectReceipts(OnScanAsync);
        SearchBox.Focus();
        await LoadAsync();
    }

    // ---- Rent ------------------------------------------------------------------------------------------------------------

    /// <summary>The catalogue's rental items, read again at every display: a changed price or duration shows on return.</summary>
    private async Task ReadOffersAsync()
    {
        List<RentalOffer> offers = [.. (await CounterItems.MenuAsync(Screen)).Where(CounterItems.IsRental).Select(p => new RentalOffer(
            p, ItemText.Name(p.DisplayName),
            RentalLength.Minutes(p) is > 0 and var minutes ? L("Durée : ", "Length: ") + Lang.Duration(minutes) : L("Échéance au choix", "Due date of your choice"),
            Screen.Format.Money(p.PriceNow ?? p.BasePrice), L("Louer", "Rent")))];
        Offers.ItemsSource = offers;
        NoOffer.IsVisible = offers.Count == 0;
    }

    /// <summary>
    /// The rental has a customer (chosen here if the sale lacks one), then enters the shared cart through the Sale path (due
    /// date and deposit asked, the engine's price).
    /// </summary>
    private async void OnRent(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not RentalOffer offer || Sale is not { } sale || _busy) return;
        _busy = true;
        try
        {
            await RunAsync(async () =>
            {
                if (Cart.Current is not { MemberId.Length: > 0 })
                {
                    CustomerChoice? renter = await CustomerPickerDialog.ShowAsync(Context, L("Choisir comme locataire", "Choose as renter"),
                        L($"Qui loue : {offer.Name} ?", $"Who is renting: {offer.Name}?"));
                    if (renter is null || await AttachAsync(ContractIds.Text(renter.Id)) is false) return;
                }
                await sale.RentAsync(offer.Product);
            });
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>The customer enters the sale (created if needed); false if an extension's question was abandoned.</summary>
    private async Task<bool> AttachAsync(string memberId)
        => await _core.SetCustomerAsync(memberId, create: true);

    // ---- Return ----------------------------------------------------------------------------------------------------------

    /// <summary>Receipt read here: only its sale's rentals stay, over all scopes.</summary>
    private async Task OnScanAsync(ScanFeed item)
    {
        if (item.ItemCase != ScanFeed.ItemOneofCase.Read || item.Read.Receipt is null) return;
        _scannedSale = PostScreen.SaleOf(item);
        if (_scope != RentalScope.All) await ChooseScopeAsync(RentalScope.All);
        else Filter();
    }

    private async Task ChooseScopeAsync(RentalScope scope)
    {
        _scope = scope;
        foreach (ToggleButton chip in Scopes.Children.OfType<ToggleButton>()) chip.IsChecked = Equals(chip.Tag, scope);
        await LoadAsync();
    }

    /// <summary>Most recent read: an older answer (another scope chosen since) does not overwrite it.</summary>
    private async Task LoadAsync()
    {
        int load = ++_load;
        await RunAsync(async () =>
        {
            ListRentalsResponse page = await _core.RentalsAsync(_scope, PageSize);
            if (load != _load) return;
            _rentals = [.. page.Items];
            Filter();
        });
    }

    private void OnSearchChanged(object? sender, TextChangedEventArgs e)
    {
        _scannedSale = null;
        Filter();
    }

    /// <summary>Search in the list read: item, customer, or at least three digits of the phone.</summary>
    private void Filter()
    {
        string text = (SearchBox.Text ?? string.Empty).Trim();
        string digits = new([.. text.Where(char.IsAsciiDigit)]);
        List<RentalLine> shown = [.. _rentals.Where(r =>
                (_scannedSale is null || (ContractIds.TryGuid(r.TransactionId, out Guid sale) && sale == _scannedSale))
                && (text.Length == 0
                    || Contains(r.ProductName, text) || Contains(r.MemberDisplayName, text) || Contains(r.CustomerName, text)
                    || (digits.Length >= 3 && new string([.. r.CustomerPhone.Where(char.IsAsciiDigit)]).Contains(digits, StringComparison.Ordinal))))
            .Select(r => new RentalLine(r, ItemText.Name(r.ProductName), r.MemberDisplayName, r.CustomerPhone,
                Screen.Format.DateTimeLabel(r.StartedAt), Screen.Format.DateTimeLabel(r.DueAt), Screen.Format.Money(r.Deposit),
                StatusText.Of(r.Status, Lang), r.Status == "out", L("Retour", "Return")))];
        Rentals.ItemsSource = shown;
        EmptyText.Text = text.Length > 0 ? L("Aucune location ne correspond à la recherche.", "No rental matches the search.") : L("Aucune location dans cette liste.", "No rental in this list.");
        EmptyText.IsVisible = shown.Count == 0;
    }

    private bool Contains(string? value, string text) => value is not null && Lang.Culture.CompareInfo.IndexOf(value, text, CompareOptions.IgnoreCase) >= 0;

    /// <summary>Only a rental that is out can be returned; the return done stays on screen for its deposit and its fees.</summary>
    private async void OnReturn(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not RentalLine { Rental.Status: "out" } line) return;
        if (await RentalReturnDialog.ShowAsync(Context, line.Rental) is not { } command) return;
        RentalReturnStep? step = null;
        await RunAsync(async () =>
        {
            RentalResponse returned = await _core.ReturnAsync(command);
            step = _returns.Add(returned.Rental ?? line.Rental);
            await LoadAsync();
        });
        if (step is null) return;
        ShowReturns();
        await ChargeFeesAsync(step);
    }

    private async void OnChargeFees(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is ReturnCard card) await ChargeFeesAsync(card.Step);
    }

    private void ShowReturns() => Returns.ItemsSource = _returns.Shown
        .Select(s => new ReturnCard(s, s.Message(Lang, Screen.Format.Money), s.FeesPending, L("Ajouter les frais", "Add the fee"))).ToList();

    /// <summary>
    /// Late fees of a return to the shared cart. The deposit to give back is confirmed first. Each line names its rental
    /// (<c>late_fee_rental_id</c>): the engine says whose fees they are, the tab follows its refusal's code. Refused or
    /// postponed, the fees stay offered (« Ajouter les frais ») on the return's card.
    /// </summary>
    private async Task ChargeFeesAsync(RentalReturnStep step)
    {
        if (!step.FeesPending || _busy || Sale is not { } sale || Shell is not { } shell) return;
        if (step.DepositFirst(Lang, Screen.Format.Money) is { } first)
        {
            if (!await shell.ConfirmAsync(L("Dépôt à rendre", "Deposit to give back"), first, L("Dépôt rendu", "Deposit given back"), L("Plus tard", "Later"))) return;
            // Kept apart from the fees: an add that fails afterwards does not ask for the deposit again.
            step.GaveDeposit();
        }
        _busy = true;
        try
        {
            await RunAsync(async () =>
            {
                try
                {
                    if (await ChargeAsync(step, sale)) sale.ShowCart();
                }
                catch (RpcException refused) when (Refusal.Of(refused).Code == "rental_fee_customer_required")
                {
                    if (await RenterAsync(step.Rental) && await ChargeAsync(step, sale)) sale.ShowCart();
                }
                catch (RpcException refused) when (Refusal.Of(refused).Code == "rental_fee_other_customer")
                {
                    // Empty cart: nothing to park, it goes to the rental's customer. Otherwise the other customer's sale is parked (it is
                    // resumed as is); Cancel changes nothing.
                    if (!Cart.HasLines)
                    {
                        if (await RenterAsync(step.Rental) && await ChargeAsync(step, sale)) sale.ShowCart();
                        return;
                    }
                    if (!await shell.ConfirmAsync(L("Vente d'un autre client", "Another customer's sale"), OtherSaleQuestion(step.Rental),
                            L("Mettre de côté", "Put on hold"), L("Annuler", "Cancel"))) return;
                    if (await sale.PutOnHoldAsync() && await RenterAsync(step.Rental) && await ChargeAsync(step, sale)) sale.ShowCart();
                }
            });
        }
        finally
        {
            _busy = false;
            ShowReturns();
        }
    }

    /// <summary>The fee lines not in the cart yet, each named by its rental: the engine checks whose they are.</summary>
    private static Task<bool> ChargeAsync(RentalReturnStep step, SaleView sale)
        => step.ChargeAsync(line => sale.AddFeeAsync(new AddItemRequest
        {
            ProductId = line.ProductId,
            Quantity = line.Quantity,
            Note = ItemText.Name(step.Rental.ProductName),
            LateFeeRentalId = step.Rental.RentalId,
        }));

    private string OtherSaleQuestion(Rental returned)
    {
        string other = Cart.Current?.MemberDisplayName ?? string.Empty, renter = returned.MemberDisplayName;
        return L($"La vente de {other} est ouverte. La mettre de côté et ouvrir une vente pour {renter} avec ses frais ?",
            $"{other}'s sale is open. Put it on hold and open a sale for {renter} with the fees?");
    }

    /// <summary>The cart takes the rental's customer; a rental without a customer removes the cart's.</summary>
    private async Task<bool> RenterAsync(Rental returned)
    {
        bool walkIn = returned.MemberId.Length == 0;
        if (walkIn && Cart.Current is not { MemberId.Length: > 0 }) return true;
        return await _core.SetCustomerAsync(returned.MemberId, create: !walkIn);
    }

    // ---- Notices ---------------------------------------------------------------------------------------------------------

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
            BannerText.Text = Screen.Explain(ex);
            Banner.IsVisible = true;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _scans?.Dispose();
            _scans = null;
        }
        base.Dispose(disposing);
    }
}
