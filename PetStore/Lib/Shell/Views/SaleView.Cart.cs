using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Google.Protobuf.Collections;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// The sale screen's cart: its lines (grouped Adoption / Matériel), the customer and the animal, the tools of the selected
/// line and of the sale, the engine's totals and Pay. Touching a line selects it; the tools act on it.
/// </summary>
public partial class SaleView
{
    /// <summary>Counter discount right (refused by the engine without it): without it, the button stays greyed out.</summary>
    private const string DiscountPermission = "sales.apply_discount";

    /// <summary>Names of the line customers chosen on this post (the line only carries the id).</summary>
    private readonly Dictionary<string, string> _lineCustomers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Photo of each line's animal (adoption, grooming, walk), read once per animal.</summary>
    private IReadOnlyDictionary<string, string> _linePhotos = new Dictionary<string, string>();
    private readonly HashSet<string> _linePhotosAsked = new(StringComparer.OrdinalIgnoreCase);

    private List<CartLine> _lines = [];

    /// <summary>Selected line: the tools act on it. The last one added or changed is selected automatically.</summary>
    private string? _selectedLineId;

    /// <summary>Quantity (thousandths) of each line at the last render: the added or changed line is found and lights up.</summary>
    private Dictionary<string, long> _shownQuantities = [];

    /// <summary>Carts parked on the server; -1 = unknown (offline), the button stays offered.</summary>
    private int _heldCount = -1;

    /// <summary>Cart shown at the last change: a sale gone makes the parked carts be read again.</summary>
    private string _lastCartId = string.Empty;

    /// <summary>The post prints a bill before payment (<c>PrintingSettings.offers_bill</c>).</summary>
    private bool _offersBill;

    /// <summary>Checkout is on screen, in place of the sale.</summary>
    private bool _paying;

    private Cart? Current => Cart.Current;

    private CartLine? SelectedLine => _selectedLineId is { } id ? Current?.Lines.FirstOrDefault(l => l.LineId == id) : null;

    /// <summary>The Customer dialog opens for this employee (member.search): otherwise its buttons are hidden.</summary>
    private bool CanPickCustomer => SessionAccess.CanView(Screen.State, typeof(CustomerPickerDialog));

    private void ShowCartTexts()
    {
        CartTitle.Text = L("Panier", "Cart");
        SalePetText.Text = L("Animal", "Pet");
        ToolTip.SetTip(RemoveCustomerButton, L("Retirer le client de la vente", "Remove the customer from the sale"));
        DiscountText.Text = L("Rabais", "Discount");
        NoteText.Text = L("Note", "Note");
        MoreText.Text = L("Autres", "More");
        LineMenuTitle.Text = L("Ligne choisie", "Chosen line");
        QuantityItemText.Text = L("Quantité", "Quantity");
        LineCustomerItemText.Text = L("Client de la ligne", "Customer for this line");
        RemoveLineItemText.Text = L("Retirer la ligne", "Remove the line");
        SaleMenuTitle.Text = L("Toute la vente", "Whole sale");
        BillItemText.Text = L("Reçu avant paiement", "Bill before payment");
        CartDiscountItemText.Text = L("Rabais panier", "Cart discount");
        PayText.Text = L("Payer", "Pay");
    }

    /// <summary>The web's narrow window: shows the cart. Here the cart is always next to the shop window.</summary>
    public void ShowCart() => Refresh();

    /// <summary>A price refusal at checkout: the tiles are stale, they are read again (the hidden tab, on its return).</summary>
    internal void TilesStale()
    {
        if (!_shown)
        {
            _catalogShown = false;
            return;
        }
        _ = OnStoreChangedAsync(StoreItems.Stale);
    }

    /// <summary>
    /// The sale's state read again after an event or a gesture. Checkout holds the screen during payments; the finished sale
    /// gives the sale back right away, its receipt on top.
    /// </summary>
    private void Refresh()
    {
        bool paying = Cart.InPayment;
        bool returning = !paying && _paying;
        _paying = paying;
        SaleScreen.IsVisible = !paying;
        PaymentHost.IsVisible = paying;
        _payment.Active = _shown;
        _payment.Visible = _shown && paying;
        if (paying) return;
        if (returning)
        {
            HideNotice();
            FocusScan();
        }
        RefreshLines();
        ShowCustomer();
        ShowTools();
        ShowTotals();
        RefreshTiles();
        _ = LoadLinePhotosAsync();
    }

    /// <summary>The sale's customer, animal and reservation, at the top of the cart.</summary>
    private void ShowCustomer()
    {
        Cart? cart = Current;
        CartReservation? reservation = cart?.Reservation;
        bool customer = cart is { MemberId.Length: > 0 };
        CartCount.Text = _lines.Count(l => l.ItemKind != "rounding") switch
        {
            0 => L("Vide", "Empty"),
            1 => L("1 ligne", "1 line"),
            int lines => string.Create(Lang.Culture, $"{lines} {L("lignes", "lines")}"),
        };
        CustomerButton.IsVisible = CanPickCustomer;
        CustomerButton.IsEnabled = reservation is null;
        CustomerButtonText.Text = customer ? L("Changer de client", "Change customer") : L("Associer un client", "Add a customer");
        SalePetButton.IsEnabled = Cart.HasCart;
        CustomerChip.IsVisible = customer;
        CustomerName.Text = cart?.MemberDisplayName;
        RemoveCustomerButton.IsVisible = reservation is null;
        PetChip.IsVisible = cart is { SubjectLabel.Length: > 0 };
        PetName.Text = cart?.SubjectLabel;
        ReservationChip.IsVisible = reservation is not null;
        if (reservation is not null)
        {
            ReservationText.Text = L("Réservation ", "Reservation ") + reservation.Number + (cart!.LocationName.Length > 0 ? " - " + cart.LocationName : string.Empty);
            ToolTip.SetTip(ReservationChip, L("Réservation reprise : ses articles sont figés, ajoutez des frais ou des paiements", "Resumed reservation: its items are locked, add fees or payments"));
        }
    }

    /// <summary>
    /// Cart lines, the adoption apart (« Adoption » then « Matériel »), according to the line's pets.sale value, never its
    /// label. The line added or whose quantity just changed is selected, brought on screen and lights up.
    /// </summary>
    private void RefreshLines()
    {
        List<CartLine> lines = [.. Current?.Lines.Where(l => l.ParentLineId.Length == 0) ?? []];
        _lines = lines;
        Lines.Children.Clear();
        if (lines.Count == 0)
        {
            _selectedLineId = null;
            _shownQuantities = [];
            Lines.Children.Add(new TextBlock
            {
                Classes = { "muted" },
                Margin = new Avalonia.Thickness(10, 16),
                Text = L("Scannez un article ou touchez une photo pour commencer.", "Scan an item or touch a photo to start."),
            });
            return;
        }

        List<CartLine> editable = [.. lines.Where(l => l.ItemKind != "rounding")];
        CartLine? touched = editable.LastOrDefault(l => !_shownQuantities.TryGetValue(l.LineId, out long shown) || shown != Milli(l));
        _shownQuantities = lines.ToDictionary(l => l.LineId, Milli);
        if (touched is not null) _selectedLineId = touched.LineId;
        else if (editable.All(l => l.LineId != _selectedLineId)) _selectedLineId = editable.LastOrDefault()?.LineId;

        foreach ((string? group, CartLine line) in CartAdoptions.Grouped(lines, Lang))
        {
            if (group is not null) Lines.Children.Add(new TextBlock { Classes = { "group" }, Text = group });
            AddRow(line, touched);
        }
    }

    private static long Milli(CartLine line) => line.Quantity?.MilliUnits ?? 0;

    /// <summary>A cart line: thumbnail (or the animal's avatar), name, the engine's amount, details and gestures.</summary>
    private void AddRow(CartLine line, CartLine? touched)
    {
        PetSaleQuote? adoption = CartAdoptions.QuoteOf(line);
        bool lineEditable = line.ItemKind != "rounding" && !line.Frozen && adoption is null;
        CartLineRow row = new() { LineId = line.LineId };

        if (PetOf(line) is { } pet)
        {
            row.Pet.IsVisible = true;
            row.Pet.PetName = pet.Name;
            row.Pet.PhotoUrl = pet.Photo;
        }
        else
        {
            row.Thumb.Url = _imageOf.GetValueOrDefault(line.ProductId);
        }

        row.Label.Text = CartAdoptions.LineName(line, Lang);
        row.Amount.Text = Screen.Format.Money(line.ShownSubtotal);
        row.Details.Text = adoption is not null
            ? string.Join(" · ", new[] { adoption.Snapshot.Species, adoption.Snapshot.Breed }.Where(s => !string.IsNullOrWhiteSpace(s)))
            : Details(line);
        row.Stepper.IsVisible = lineEditable;
        row.QuantityButton.Content = Screen.Format.Quantity(line.Quantity, line.SaleUnit);
        ToolTip.SetTip(row.QuantityButton, L("Taper la quantité", "Type the quantity"));
        Avalonia.Automation.AutomationProperties.SetName(row.LessButton, L("Retirer un", "One less"));
        Avalonia.Automation.AutomationProperties.SetName(row.MoreButton, L("Ajouter un", "One more"));
        row.LessButton.Click += async (_, e) => await StepLineAsync(line, -1);
        row.MoreButton.Click += async (_, e) => await StepLineAsync(line, 1);
        row.QuantityButton.Click += async (_, _) =>
        {
            _selectedLineId = line.LineId;
            await QuantityAsync();
        };

        if (line.MemberId is { Length: > 0 } lineCustomer)
        {
            row.Customer.IsVisible = true;
            row.Customer.Text = L("Client : ", "Customer: ") + (_lineCustomers.GetValueOrDefault(lineCustomer) ?? L("autre membre de la famille", "another family member"));
        }
        if (!string.IsNullOrWhiteSpace(line.Note))
        {
            row.Note.IsVisible = true;
            row.Note.Text = line.Note;
        }
        if (PendingOn(line) is { } pending)
        {
            row.AskButton.IsVisible = true;
            row.AskButton.Content = pending.Title;
            row.AskButton.Click += async (_, _) => await ResolveAsync(pending);
        }

        row.Select(line.LineId == _selectedLineId);
        row.PointerPressed += (_, _) => SelectLine(line);
        Lines.Children.Add(row);
        if (line == touched) Dispatcher.UIThread.Post(row.Flash, DispatcherPriority.Loaded);
    }

    /// <summary>A line's animal (adopted, or targeted by a service): its name and photo; null for a plain item.</summary>
    private (string Name, string? Photo)? PetOf(CartLine line)
    {
        string pet = CartAdoptions.AnimalOf(line) is { } animal ? ContractIds.Text(animal) : line.SubjectDocumentId;
        if (pet.Length == 0) return null;
        string name = CartAdoptions.QuoteOf(line)?.Snapshot.Name is { Length: > 0 } quoted ? quoted
            : line.SubjectLabel.Length > 0 ? line.SubjectLabel : line.DisplayName;
        return (name, _linePhotos.GetValueOrDefault(pet));
    }

    /// <summary>A line's thumbnail for checkout: the animal's photo, otherwise the item's (the same as in the cart).</summary>
    private Control LineArt(CartLine line)
    {
        Border frame = new()
        {
            Width = 40,
            Height = 40,
            CornerRadius = new Avalonia.CornerRadius(10),
            ClipToBounds = true,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
        };
        frame.Bind(Border.BackgroundProperty, frame.GetResourceObservable("PhotoBrush"));
        frame.Child = PetOf(line) is { } pet
            ? new Ui.PetAvatar { PetName = pet.Name, PhotoUrl = pet.Photo, CornerRadius = new Avalonia.CornerRadius(10) }
            : new Ui.MediaImage { Url = _imageOf.GetValueOrDefault(line.ProductId), Stretch = Avalonia.Media.Stretch.UniformToFill };
        return frame;
    }

    /// <summary>Quantity, unit price and what the engine says about the line (discount, rental return, deposit, appointment).</summary>
    private string Details(CartLine line)
        => (line.Frozen ? L("Réservé   ", "Reserved   ") : string.Empty)
            + $"{Screen.Format.Quantity(line.Quantity, line.SaleUnit)} x {Screen.Format.Money(line.UnitPrice)}"
            + (line.LineDiscount is { Cents: > 0 } ? $"   {L("rabais", "discount")} -{Screen.Format.Money(line.LineDiscount)}" : string.Empty)
            + (line.RentalDueAt is { } due ? $"   {L("Retour", "Return")} {Screen.Format.DateTimeLabel(due)}" : string.Empty)
            + (RentalDeposit.OnLine(line, Lang, Screen.Format.Money) is { } deposit ? $"   {deposit}" : string.Empty)
            + (line.ServiceAppointmentId.Length > 0 ? L("   Rendez-vous", "   Appointment") : string.Empty);

    /// <summary>Question left on a line by an extension.</summary>
    private Interaction? PendingOn(CartLine line)
        => Current?.PendingInteractions.FirstOrDefault(q => q.TargetKind == InteractionTargetKind.Line && q.LineId == line.LineId);

    /// <summary>Touching a line selects it, without rebuilding anything.</summary>
    private void SelectLine(CartLine line)
    {
        if (line.ItemKind == "rounding") return;
        _selectedLineId = line.LineId;
        foreach (CartLineRow row in Lines.Children.OfType<CartLineRow>()) row.Select(row.LineId == line.LineId);
        ShowTools();
    }

    /// <summary>
    /// Photos of the animals targeted by the lines (animal adopted, groomed or walked), read by PetPhotos; a line without a
    /// photo keeps its animal's initial.
    /// </summary>
    private async Task LoadLinePhotosAsync()
    {
        string[] ids = [.. _lines.Select(l => CartAdoptions.AnimalOf(l) is { } animal ? ContractIds.Text(animal) : l.SubjectDocumentId)
            .Where(id => id.Length > 0 && _linePhotosAsked.Add(id))];
        if (ids.Length == 0) return;
        IReadOnlyDictionary<string, string> photos = await PetPhotos.OfDocumentsAsync(Screen, _linePhotos.Keys.Concat(ids));
        if (photos.Count == _linePhotos.Count) return;
        _linePhotos = photos;
        RefreshLines();
    }

    /// <summary>Tools of the selected line and of the sale: greyed out when the gesture makes no sense or is not allowed.</summary>
    private void ShowTools()
    {
        CartLine? selected = SelectedLine;
        CartReservation? reservation = Current?.Reservation;
        bool editable = selected is not null && selected.ItemKind != "rounding" && !selected.Frozen;
        bool canDiscount = Screen.Can(DiscountPermission);
        string? discountTip = canDiscount ? null : L("Votre rôle ne permet pas d'accorder un rabais.", "Your role does not allow granting a discount.");

        DiscountButton.IsEnabled = editable && canDiscount;
        ToolTip.SetTip(DiscountButton, discountTip);
        NoteButton.IsEnabled = editable;

        // The middle button parks the sale; with an empty cart, it resumes a parked cart.
        bool hold = Cart.HasLines || _heldCount == 0;
        HoldIcon.Kind = hold ? "cote" : "retour";
        HoldText.Text = hold
            ? L("Mettre de côté", "Put on hold")
            : _heldCount > 0 ? string.Create(Lang.Culture, $"{L("En attente", "On hold")} ({_heldCount})") : L("En attente", "On hold");
        HoldButton.IsEnabled = hold ? Cart.HasLines && reservation is null : true;
        ToolTip.SetTip(HoldButton, hold ? null : L("Reprendre un panier en attente", "Resume a cart on hold"));

        MoreButton.IsEnabled = Cart.HasCart || _heldCount == 0;
        LineMenu.IsVisible = selected is not null;
        QuantityItem.IsEnabled = editable;
        LinePetItem.IsEnabled = editable;
        LinePetItemText.Text = selected is not null && PendingOn(selected) is not null ? L("Animal ?", "Pet?") : L("Animal de la ligne", "Pet for this line");
        LineCustomerItem.IsVisible = CanPickCustomer;
        LineCustomerItem.IsEnabled = editable;
        RemoveLineItem.IsEnabled = editable;
        BillItem.IsVisible = _offersBill;
        BillItem.IsEnabled = Cart.HasLines;
        CartDiscountItem.IsEnabled = Cart.HasLines && canDiscount && reservation is null;
        ToolTip.SetTip(CartDiscountItem, discountTip);
        CancelItem.IsEnabled = Cart.HasCart;
        CancelItemText.Text = reservation is null ? L("Annuler la vente", "Cancel the sale") : L("Quitter la réservation", "Leave the reservation");
        PayButton.IsEnabled = Cart.HasLines;
    }

    /// <summary>Totals as the engine gives them: subtotal, discount, each tax, total; a reservation's balance.</summary>
    private void ShowTotals()
    {
        Cart? cart = Current;
        CartReservation? reservation = cart?.Reservation;
        Totals.Children.Clear();
        Totals.RowDefinitions.Clear();
        AddTotal(L("Sous-total", "Subtotal"), Screen.Format.Money(cart?.Subtotal));
        if (cart?.DiscountTotal is { Cents: > 0 }) AddTotal(L("Rabais", "Discount"), "-" + Screen.Format.Money(cart.DiscountTotal), "success");
        if (cart is { TaxTotals.Count: > 0 })
        {
            foreach (CartTaxTotal tax in cart.TaxTotals) AddTotal(TaxNames.Of(tax.TaxCode, Lang.Culture.Name), Screen.Format.Money(tax.Amount));
        }
        else
        {
            AddTotal(L("Taxes", "Taxes"), Screen.Format.Money(cart?.TaxTotal));
        }
        AddTotal(L("Total", "Total"), Screen.Format.Money(cart?.GrandTotal), "total");
        if (reservation is not null)
        {
            AddTotal(L("Déjà payé", "Already paid"), Screen.Format.Money(cart?.PaidTotal));
            AddTotal(L("Solde dû", "Balance due"), Screen.Format.Money(cart?.RemainingDue), "total");
        }
        PayAmount.Text = Screen.Format.Money(reservation is null ? cart?.GrandTotal : cart?.RemainingDue);
    }

    private void AddTotal(string label, string amount, string? style = null)
    {
        int row = Totals.RowDefinitions.Count;
        Totals.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        TextBlock name = new() { Text = label, Classes = { "muted" } };
        TextBlock value = new() { Text = amount, FontWeight = Avalonia.Media.FontWeight.SemiBold, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };
        if (style == "total")
        {
            name.Classes.Remove("muted");
            name.FontWeight = value.FontWeight = Avalonia.Media.FontWeight.ExtraBold;
            name.FontSize = value.FontSize = 18;
        }
        else if (style == "success")
        {
            name.Classes.Add("success");
            value.Classes.Add("success");
        }
        Grid.SetRow(name, row);
        Grid.SetRow(value, row);
        Grid.SetColumn(value, 1);
        Totals.Children.Add(name);
        Totals.Children.Add(value);
    }

    /// <summary>Quantity of the item already in the cart (a count of units, never an amount); zero if it is not there.</summary>
    private decimal InCart(Product product)
        => _lines.Where(l => l.ProductId == product.ProductId && l.ItemKind != "rounding").Sum(l => ScreenFormat.Units(l.Quantity));

    /// <summary>
    /// An extension waits for an answer before applying the gesture (<c>CartResponse.question</c>): we ask for it, then the
    /// gesture is replayed with it. Null when the question is abandoned.
    /// </summary>
    private Task<string?> AskAsync(Interaction question)
        => InteractionChoiceDialog.ShowAsync(Context, question, CustomerOf(LineOf(question)));

    /// <summary>Question left on a line (optional item, customer changed): it is answered whenever one wants.</summary>
    private async Task ResolveAsync(Interaction question)
    {
        if (await InteractionChoiceDialog.ShowAsync(Context, question, CustomerOf(LineOf(question))) is not { } value) return;
        await RunAsync(() => _core.ResolveAsync(question, value));
    }

    private static string? LineOf(Interaction question)
        => question.TargetKind == InteractionTargetKind.Line && question.LineId.Length > 0 ? question.LineId : null;

    /// <summary>The line's customer, otherwise the sale's.</summary>
    private Guid? CustomerOf(string? lineId)
    {
        string member = (lineId is { } id ? Current?.Lines.FirstOrDefault(l => l.LineId == id)?.MemberId : null) is { Length: > 0 } line
            ? line
            : Current?.MemberId ?? string.Empty;
        return ContractIds.TryGuid(member, out Guid customer) ? customer : null;
    }

    /// <summary>Chooses a line's (or the sale's) animal among the customer's, or removes it.</summary>
    private Task PickPetAsync(string? lineId, string title) => RunAsync(async () =>
    {
        Guid? customer = CustomerOf(lineId);
        Task<PetNames> names = PetNames.LoadAsync(Screen, Lang);
        Task<ListDocumentsResponse> pets = customer is { } id
            ? _core.PetsOfAsync(id)
            : Task.FromResult(new ListDocumentsResponse());
        await Task.WhenAll(names, pets);
        PetNames described = await names;
        Interaction question = new()
        {
            Code = PetsExtension.Pet,
            PluginCode = PetsExtension.Code,
            Kind = InteractionKind.Choice,
            Required = false,
            TargetKind = lineId is null ? InteractionTargetKind.Cart : InteractionTargetKind.Line,
            LineId = lineId ?? string.Empty,
            Title = L("Pour quel animal ?", "For which pet?"),
            Message = title,
            SearchDocumentType = PetsExtension.Pet,
            CreateDocumentType = PetsExtension.Pet,
        };
        question.Choices.AddRange((await pets).Documents.Select(PetView.From).Where(p => p.Id is not null)
            .Select(p => new InteractionChoice { Value = ContractIds.Text(p.Id!.Value), Label = p.Name, Detail = described.Describe(p) }));
        if (await InteractionChoiceDialog.AskAsync(Context, question, customer) is not { } answer) return;
        // The label comes from the choice itself: no re-read of the record. Skip removes the animal.
        bool chosen = ContractIds.TryGuid(answer.Value, out _);
        await _core.SetPetAsync(lineId, chosen ? answer.Value : string.Empty, chosen ? answer.Label ?? string.Empty : string.Empty);
    });

    private async void OnSalePet(object? sender, RoutedEventArgs e) => await PickPetAsync(null, L("Animal de toute la vente", "Pet for the whole sale"));

    /// <summary>A line's - and + buttons: the line becomes the selected one, then changes by one step (100 g for bulk).</summary>
    private Task StepLineAsync(CartLine line, decimal delta)
    {
        decimal step = string.IsNullOrEmpty(line.SaleUnit) ? delta : delta * 0.1m;
        _selectedLineId = line.LineId;
        return SetQuantityAsync(line, ScreenFormat.Units(line.Quantity) + step);
    }

    /// <summary>A line's new quantity; zero or less removes it, as at the register.</summary>
    private Task SetQuantityAsync(CartLine line, decimal units)
        => RunAsync(() => units <= 0 ? _core.RemoveLineAsync(line.LineId) : _core.SetQuantityAsync(line.LineId, units));

    private async void OnQuantity(object? sender, RoutedEventArgs e)
    {
        MoreButton.Flyout?.Hide();
        await QuantityAsync();
    }

    /// <summary>Quantity typed in one go: 12 units = one touch, 12, Enter.</summary>
    private async Task QuantityAsync()
    {
        if (SelectedLine is not { } line) return;
        QuantityDialog dialog = new(Context, line.DisplayName, ScreenFormat.Units(line.Quantity), line.SaleUnit);
        if (await Context.ShowDialogAsync<decimal?>(dialog) is not { } quantity) return;
        await SetQuantityAsync(line, quantity);
    }

    private async void OnLineDiscount(object? sender, RoutedEventArgs e)
    {
        if (SelectedLine is { } line) await DiscountAsync(line.LineId, line.DisplayName, line.DiscountBase);
    }

    private async void OnCartDiscount(object? sender, RoutedEventArgs e)
    {
        MoreButton.Flyout?.Hide();
        await DiscountAsync(null, L("Articles", "Items"), Current?.DiscountBase);
    }

    /// <summary>Discount on the cart (<paramref name="lineId"/> null) or a line: a percentage in one touch, an amount, or removal.</summary>
    private async Task DiscountAsync(string? lineId, string target, Money? discountBase)
    {
        DiscountDialog dialog = new(Context, target, discountBase ?? new Money(), DiscountsOn(lineId).Any(), entry => PreviewAsync(entry, lineId));
        if (await Context.ShowDialogAsync<DiscountDialog.Choice>(dialog) is not { } choice) return;
        if (choice.RemoveRequested)
        {
            await RunAsync(() => RemoveDiscountsAsync(lineId));
        }
        else if (choice.Entry is { } entry)
        {
            await RunAsync(() => _core.ApplyDiscountAsync(entry, lineId, choice.Reason));
        }
    }

    /// <summary>Discounts set on the cart (<paramref name="lineId"/> null) or on a line.</summary>
    private IEnumerable<AppliedDiscount> DiscountsOn(string? lineId)
        => Current?.AppliedDiscounts.Where(d => d.AppliedToLineId == (lineId ?? string.Empty)) ?? [];

    /// <summary>What the typed discount would take off, told by the engine; null when it does not answer (the gesture will say why).</summary>
    private async Task<SalePreviewDiscountResponse?> PreviewAsync(DiscountEntry entry, string? lineId)
    {
        try
        {
            return await _core.PreviewDiscountAsync(entry, lineId);
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
            return null;
        }
    }

    private async Task<CartResponse?> RemoveDiscountsAsync(string? lineId)
    {
        CartResponse? removed = null;
        foreach (string discountId in DiscountsOn(lineId).Select(d => d.DiscountId).ToList())
        {
            removed = await _core.RemoveDiscountAsync(discountId);
        }
        return removed;
    }

    private async void OnNote(object? sender, RoutedEventArgs e)
    {
        if (SelectedLine is not { } line) return;
        if (Shell is null || await Shell.PromptAsync(L("Note de la ligne", "Line note"), line.Note ?? string.Empty) is not { } note) return;
        await RunAsync(() => _core.SetNoteAsync(line.LineId, note));
    }

    /// <summary>The line's animal; a question left on the line by an extension goes first.</summary>
    private async void OnLinePet(object? sender, RoutedEventArgs e)
    {
        MoreButton.Flyout?.Hide();
        if (SelectedLine is not { } line) return;
        if (PendingOn(line) is { } pending) await ResolveAsync(pending);
        else await PickPetAsync(line.LineId, line.DisplayName);
    }

    private async void OnLineCustomer(object? sender, RoutedEventArgs e)
    {
        MoreButton.Flyout?.Hide();
        if (SelectedLine is not { } line) return;
        if (await CustomerPickerDialog.ShowAsync(Context, L("Client de cette ligne", "Customer of this line")) is not { } member) return;
        string id = ContractIds.Text(member.Id);
        bool isSaleCustomer = string.Equals(id, Current?.MemberId, StringComparison.OrdinalIgnoreCase);
        if (!isSaleCustomer) _lineCustomers[id] = member.DisplayName;
        await RunAsync(() => _core.SetLineCustomerAsync(line.LineId, isSaleCustomer ? string.Empty : id));
    }

    private async void OnRemoveLine(object? sender, RoutedEventArgs e)
    {
        MoreButton.Flyout?.Hide();
        if (SelectedLine is not { } line) return;
        await RunAsync(() => _core.RemoveLineAsync(line.LineId));
    }

    /// <summary>The cart goes to checkout; an extension may ask first.</summary>
    private async void OnPay(object? sender, RoutedEventArgs e) => await GuardAsync(PayButton, _core.BeginPaymentAsync);

    /// <summary>Full cart: it is parked. Empty cart: a parked cart comes back.</summary>
    private async void OnHoldOrResume(object? sender, RoutedEventArgs e)
    {
        if (Cart.HasLines || _heldCount == 0) await PutOnHoldAsync();
        else await ResumeAsync();
    }

    /// <summary>
    /// « Mettre de côté », for its button as for the fees of another customer's return: the sale is kept on the server under
    /// the customer's name, otherwise the time, and is resumed as is. True when it is parked.
    /// </summary>
    public async Task<bool> PutOnHoldAsync()
    {
        bool held = false;
        await GuardAsync(HoldButton, async () =>
        {
            // Without a customer, the screen names the cart by the time in its language (the server would write it in French).
            string? label = string.IsNullOrEmpty(Current?.MemberDisplayName)
                ? L("Panier de ", "Cart of ") + Screen.Format.TimeLabel(Google.Protobuf.WellKnownTypes.Timestamp.FromDateTime(DateTime.UtcNow))
                : null;
            if (await Cart.HoldAsync(label) is not { } saved) return;
            held = true;
            ShowNotice(L($"Panier mis de côté : {saved.Label}.", $"Cart put on hold: {saved.Label}."), string.Empty, problem: false);
        });
        await RefreshHeldCountAsync();
        ShowTools();
        return held;
    }

    private async Task ResumeAsync()
    {
        await GuardAsync(HoldButton, async () =>
        {
            RepeatedField<SavedCart> held = await Cart.ListHeldAsync();
            if (await Context.ShowDialogAsync<string>(new HeldCartsDialog(Context, held)) is { } cartId) await Cart.ResumeHeldAsync(cartId);
        });
        await RefreshHeldCountAsync();
        ShowTools();
    }

    private async Task RefreshHeldCountAsync()
    {
        try
        {
            _heldCount = (await Cart.ListHeldAsync()).Count;
        }
        catch (RpcException)
        {
            _heldCount = -1;
        }
    }

    /// <summary>What the post prints: the bill before payment is offered only if one prints.</summary>
    private async Task ReadPrintingAsync()
    {
        try
        {
            _offersBill = (await Cart.PrintingAsync()).OffersBill;
        }
        catch (RpcException ex)
        {
            _offersBill = false;
            Screen.Report(ex);
        }
    }

    /// <summary>Bill before payment: the post prints the original, revises it or reproduces it; a failure is told as the post writes it.</summary>
    private async void OnBill(object? sender, RoutedEventArgs e)
    {
        MoreButton.Flyout?.Hide();
        await GuardAsync(BillItem, async () =>
        {
            PrintingBillResponse bill = await _core.PrintBillAsync();
            await Cart.RefreshAsync();
            if (!bill.Printed && bill.Failures.Count > 0) ShowMessage(string.Join(" ", bill.Failures), error: true);
        });
    }

    private async void OnCancelSale(object? sender, RoutedEventArgs e)
    {
        MoreButton.Flyout?.Hide();
        bool reservation = Current?.Reservation is not null;
        if (Shell is null || !await Shell.ConfirmAsync(
                reservation ? L("Quitter la réservation", "Leave the reservation") : L("Annuler la vente", "Cancel the sale"),
                reservation
                    ? L("Quitter la réservation reprise ? Elle reste enregistrée telle quelle ; les ajouts et paiements de cette reprise sont oubliés.",
                        "Leave the resumed reservation? It stays saved as it was; the additions and payments of this resumption are dropped.")
                    : L("Annuler la vente en cours ? Les articles seront retirés.", "Cancel the current sale? The items will be removed."),
                reservation ? L("Quitter", "Leave") : L("Annuler la vente", "Cancel the sale"),
                reservation ? L("Rester", "Stay") : L("Garder la vente", "Keep the sale"), danger: true))
        {
            return;
        }
        await GuardAsync(CancelItem, async () =>
        {
            // An extension may keep the sale: it says why.
            if (await Cart.CancelAsync() is { Cancelled: false, Question: null, Message.Length: > 0 } kept) ShowMessage(kept.Message, error: true);
        });
    }

    private async void OnPickCustomer(object? sender, RoutedEventArgs e)
    {
        if (await CustomerPickerDialog.ShowAsync(Context, L("Associer à la vente", "Add to the sale")) is not { } member) return;
        await AssociateAsync(ContractIds.Text(member.Id));
    }

    private async void OnRemoveCustomer(object? sender, RoutedEventArgs e) => await AssociateAsync(string.Empty);

    /// <summary>The sale's customer; empty removes it. A customer who owes a balance has the post say so.</summary>
    private Task AssociateAsync(string memberId)
        => RunAsync(() => _core.SetCustomerAsync(memberId));
}
