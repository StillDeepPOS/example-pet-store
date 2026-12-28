using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Google.Protobuf.Collections;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>A shop window tile: the item and what the tile shows of it.</summary>
public sealed record SaleTile(Product Product, string Name, string Sku, string Price, string? ImageUrl, IBrush? Back, string? InCart)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Name;

    public bool Chosen => InCart is not null;
}

/// <summary>
/// Sale tab in two screens: the sale (scan, catalogue, cart) then checkout, according to what the post says. Everything
/// goes through the contract: the post's sale (<see cref="SaleCart"/>), the reads awaited here (<c>ScanService.Expect</c>,
/// SALE profile: an item goes into the cart through the post), the catalogue, the gestures and their refusals. A code typed
/// in the scan field comes in through the same door as a read; no computation is done here. This file holds the shop
/// window and the notices; the cart and its gestures are in SaleView.Cart.cs.
/// </summary>
[RequiresPermission("sales.create_cart")]
public partial class SaleView : PosView
{
    /// <summary>Items read per page, like the register's search.</summary>
    private const int PageSize = 80;

    /// <summary>Reads already handled: an input comes back through the call and through the wait, only once on screen.</summary>
    private const int RememberedScans = 32;

    /// <summary>Every call this screen makes to the POS core (SaleView.Core.cs).</summary>
    private readonly SaleCore _core;

    private readonly string? _productKind;
    private readonly Queue<string> _scanOrder = new();
    private readonly HashSet<string> _scanSeen = new(StringComparer.Ordinal);
    private readonly SearchTurns _searches = new();
    private readonly DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly DispatcherTimer _filterTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly SaleReceipt _receipt;
    private readonly CardSalesPanel _cards;
    private readonly PaymentView _payment;

    /// <summary>The tab is displayed (between <see cref="ShownAsync"/> and <see cref="Hidden"/>).</summary>
    private bool _shown;

    /// <summary>Read wait and the cart it fills; redone when the sale changes cart.</summary>
    private IDisposable? _expect;
    private string? _expectedCartId;

    /// <summary>Catalogue loaded once: the tab comes back as it was left.</summary>
    private bool _catalogShown;
    private string? _categoryId;

    /// <summary>Items read (search, category, or input that designates several) and their number in the catalogue.</summary>
    private RepeatedField<Product> _found = [];
    private long _foundTotal;

    /// <summary>Items for the sale of a specific animal: never as tiles, they go through the Adoption tab.</summary>
    private HashSet<string> _individualSale = new(StringComparer.Ordinal);

    /// <summary>Photo of each item seen in the catalogue: the thumbnail of its line in the cart.</summary>
    private readonly Dictionary<string, string> _imageOf = new(StringComparer.Ordinal);

    /// <summary>Items found by a validated search (Enter): shown in place of another tab's shop window.</summary>
    private bool _matchesShown;

    /// <summary>The scan field's text already answered; a change back to it, such as the screen emptying the field, filters nothing.</summary>
    private string _filterText = string.Empty;

    /// <summary>The read that precedes or follows the notice was looking for an item, online, without finding anything.</summary>
    private bool _unknownProduct;

    /// <summary>Code of the last notice shown: the unknown item gets its two gestures there, whatever the arrival order.</summary>
    private string _shownNotice = string.Empty;

    /// <summary>Quantity announced for the next item (« 12* »), told by the post; null = one unit.</summary>
    private Quantity? _nextQuantity;

    /// <param name="productKind">« service » at the salon: the register shows only services; null at the store.</param>
    /// <param name="showcase">
    /// Shop window shown in place of the catalogue (the Adoption tab's gallery): same sale, same cart, same payment. The scan
    /// field stays on top; a typed name shows the items found in place of the shop window.
    /// </param>
    public SaleView(PosContext context, string? productKind, Control? showcase = null) : base(context)
    {
        _core = new SaleCore(context.Screen, context.Cart);
        _productKind = productKind;
        InitializeComponent();
        // Receipt, cards and checkout: three screens of the sale, each in its own file.
        _receipt = new SaleReceipt(context);
        _cards = new CardSalesPanel(context, SellCardTileAsync);
        _payment = new PaymentView(context) { LineArt = LineArt };
        ReceiptHost.Content = _receipt;
        CardsHost.Content = _cards;
        PaymentHost.Content = _payment;
        if (showcase is not null)
        {
            ShowcaseHost.Content = showcase;
            ShowcaseHost.IsVisible = true;
            TilesScroll.IsVisible = false;
            Filters.IsVisible = false;
        }
        ShowTexts();
        _noticeTimer.Tick += (_, _) =>
        {
            _noticeTimer.Stop();
            HideNotice();
        };
        _filterTimer.Tick += async (_, _) =>
        {
            _filterTimer.Stop();
            await FilterAsync();
        };

        // The post's sale: its cart changes through gestures and through the post's events.
        Cart.Changed += OnCartChanged;
        Cart.Noticed += OnNoticed;
        ListenContract(OnEventAsync, Event.PayloadOneofCase.Notice, Event.PayloadOneofCase.OfflineCopyRefreshed);
        ListenContract(OnLinkChangedAsync, Event.PayloadOneofCase.RegisterLinkChanged);
        Keep(Screen.Events.OnResumed(OnResumedAsync));
        Refresh();
    }

    private void ShowTexts()
    {
        ScanBox.PlaceholderText = L("Scannez ou tapez un nom", "Scan or type a name");
        AddText.Text = L("Ajouter", "Add");
        ToolTip.SetTip(NextQuantity, L("Quantité du prochain article (touchez pour l'oublier)", "Quantity of the next item (touch to clear it)"));
        ScanHelp.Text = L("Article, carte ou nom ; 12* avant le scan pour 12 unités.", "Item, card or name; 12* before the scan for 12 units.");
        SearchByNameButton.Content = L("Chercher par nom", "Search by name");
        MiscItemButton.Content = L("Article divers", "Miscellaneous item");
        RepriceButton.Content = L("Remettre au prix du catalogue", "Set back to the catalog price");
        ItemsPane.Content = L("Articles", "Items");
        CardsPane.Content = L("Cartes", "Cards");
        ShowCartTexts();
    }

    /// <summary>
    /// The tab shows: it waits for the sale's reads, reads again what the post prints and the kept sale (or this shift's open
    /// sale), reads the catalogue the first time and recounts the carts.
    /// </summary>
    public override async Task ShownAsync()
    {
        _shown = true;
        // The extensions' questions open over the shown sale screen (Sale or Adoption).
        Cart.Ask = AskAsync;
        FollowExpect();
        Refresh();
        FocusScan();
        await TaxNames.LoadAsync(Screen.Client, Lang.Culture.Name);
        await ReadPrintingAsync();
        await Cart.RestoreAsync();
        if (!_catalogShown) _catalogShown = await LoadCatalogAsync();
        await RefreshHeldCountAsync();
        Refresh();
    }

    /// <summary>The tab hides: it no longer waits for reads (a displayed notice stays).</summary>
    public override void Hidden()
    {
        _shown = false;
        _matchesShown = false;
        StopExpect();
        _noticeTimer.Stop();
    }

    /// <summary>The scan field takes the focus back: a scanner's Enter never touches a cart button.</summary>
    private void FocusScan()
    {
        if (_shown && !Cart.InPayment) Dispatcher.UIThread.Post(() => ScanBox.Focus());
    }

    /// <summary>Takes payment for an appointment opened from the agenda; held by a reservation, the reservation comes back to the cart.</summary>
    public async Task AddAppointmentAsync(SaleAppointment appointment)
    {
        ArgumentNullException.ThrowIfNull(appointment);
        if (appointment.ReservationId is { } reservation)
        {
            await RunAsync(() => Cart.ResumeReservationAsync(ContractIds.Text(reservation)));
            return;
        }
        if (Current is not { MemberId.Length: > 0 } && appointment.MemberId is { } member)
        {
            await RunAsync(() => _core.SetCustomerAsync(ContractIds.Text(member)));
        }
        // Read again afterwards: a refused attachment leaves the sale without a customer, the appointment's customer becomes the line's.
        string customer = Current?.MemberId ?? string.Empty;
        string owner = appointment.MemberId is { } id ? ContractIds.Text(id) : string.Empty;
        string lineMember = owner.Length > 0 && !string.Equals(owner, customer, StringComparison.OrdinalIgnoreCase) ? owner : string.Empty;
        if (lineMember.Length > 0 && appointment.MemberName is { } name) _lineCustomers[lineMember] = name;
        await RunAsync(() => AddAsync(new AddItemRequest
        {
            ProductId = ContractIds.Text(appointment.ServiceProductId),
            Quantity = SaleUnits.Of(1m),
            ServiceAppointmentId = ContractIds.Text(appointment.Id),
            LineMemberId = lineMember,
            SubjectDocumentId = appointment.SubjectDocumentId is { } pet ? ContractIds.Text(pet) : string.Empty,
            SubjectLabel = appointment.SubjectLabel ?? string.Empty,
        }));
    }

    /// <summary>Resumes an open reservation (customer file): it becomes the sale, its reserved lines frozen.</summary>
    public Task ResumeReservationAsync(Guid transactionId)
        => RunAsync(() => Cart.ResumeReservationAsync(ContractIds.Text(transactionId)));

    /// <summary>
    /// Item added from a conversation or a record: read again from the catalogue then offered like a tile. The text of a card
    /// that cannot be sold here comes back (null otherwise); an engine refusal throws <see cref="RpcException"/>.
    /// </summary>
    public async Task<string?> OfferProductAsync(string productId)
    {
        Product product = await _core.ItemAsync(productId);
        if (!string.IsNullOrWhiteSpace(product.ImageUrl)) _imageOf[product.ProductId] = product.ImageUrl;
        if (CardSale.IsCard(product)) return await SellCardAsync(product.ProductId);
        if (product.NeedsDetails.Count > 0) await AskItemDetailsAsync(product, forgetAnnounced: true);
        else await AddAsync(new AddItemRequest { ProductId = product.ProductId, TakeAnnouncedQuantity = true });
        return null;
    }

    /// <summary>The window's notices when the sale is on screen (pause refused, sign-out refused): in the banner.</summary>
    public void Notify(string message, bool warning) => ShowNotice(message, string.Empty, warning);

    /// <summary>
    /// Renting from the Rentals tab: the rental enters the shared cart through the same path as a Sale item (detail asked, then
    /// add).
    /// </summary>
    public async Task RentAsync(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);
        int before = Current?.Lines.Count ?? 0;
        await AskItemDetailsAsync(product, forgetAnnounced: _nextQuantity is not null);
        // The deposit is the contract's guarantee, outside the total: the cashier takes it separately (amount read on the line).
        if ((Current?.Lines.Count ?? 0) > before && RentalDeposit.TakeAside(Current, Lang, Screen.Format.Money) is { } aside)
        {
            ShowMessage(aside, error: false);
        }
    }

    /// <summary>
    /// A late-fee line from a rental return: it enters through the register's single add point, at the catalogue price. False if
    /// it is refused or abandoned.
    /// </summary>
    public async Task<bool> AddFeeAsync(AddItemRequest fee)
    {
        ArgumentNullException.ThrowIfNull(fee);
        return await AddAsync(fee) is { Cancelled: false };
    }

    /// <summary>The sale changed (gesture, post event): the wait follows its cart, the screen redraws.</summary>
    private void OnCartChanged() => Dispatcher.UIThread.Post(() =>
    {
        if (!_shown) return;
        FollowExpect();
        if (Cart.CartId != _lastCartId)
        {
            bool left = _lastCartId.Length > 0;
            _lastCartId = Cart.CartId;
            if (left) _ = RefreshHeldCountAsync();
        }
        Refresh();
    });

    /// <summary>Notices returned by a gesture (extension, customer who owes a balance), already in the post's language.</summary>
    private void OnNoticed(Notice notice) => Dispatcher.UIThread.Post(() =>
    {
        if (_shown) ShowNotice(notice.Message, notice.PluginCode, notice.Level is NoticeLevel.Warning or NoticeLevel.Error);
    });

    /// <summary>
    /// The post's notices (read refused, receipt not printed...) and refreshed copy: the tiles follow the server's prices. Shift
    /// gesture notices are told by the window; a notice about another cart does not concern this sale, except an after-sale
    /// notice (<c>document_id</c>: receipt not printed for the previous sale).
    /// </summary>
    private async Task OnEventAsync(Event received)
    {
        if (StoreItems.MustReload(received))
        {
            if (_shown) await OnStoreChangedAsync(received);
            else _catalogShown = false;
            return;
        }
        if (!_shown || received.PayloadCase != Event.PayloadOneofCase.Notice || Shell is { ShowsSale: false }) return;
        NoticeEvent notice = received.Notice;
        if (MainShell.ShownByShell(notice.Code)) return;
        if (notice.DocumentId.Length == 0 && notice.CartId.Length > 0 && Cart.CartId.Length > 0
            && !string.Equals(notice.CartId, Cart.CartId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        ShowNotice(notice.Message, notice.Code, notice.Level is NoticeLevel.Warning or NoticeLevel.Error);
    }

    /// <summary>The server answers again: the notices that said it did not (offline selling closed, copy late) are no longer true.</summary>
    private Task OnLinkChangedAsync(Event received)
    {
        if (Screen.ServerConnected && LinkNotices.GoesWhenTheServerAnswers(_shownNotice)) HideNotice();
        return Task.CompletedTask;
    }

    /// <summary>Stream reconnected: the tiles are read again as after a price change; hidden, the tab reads again on return.</summary>
    private async Task OnResumedAsync()
    {
        if (!_shown)
        {
            _catalogShown = false;
            return;
        }
        await OnStoreChangedAsync(StoreItems.Stale);
        await RefreshHeldCountAsync();
        Refresh();
    }

    /// <summary>
    /// A price may have moved: the tiles are read again; an item already in the cart at the old price, as the post says, is
    /// told, and the banner offers to bring those lines back to the catalogue price.
    /// </summary>
    private async Task OnStoreChangedAsync(Event received)
    {
        if (!StoreItems.MustReload(received)) return;
        await LoadProductsAsync();
        if (!StoreItems.CartBehind(await Cart.CompareCatalogAsync())) return;
        ShowMessage(StoreItems.PricesMoved(Lang), error: true);
        RepriceButton.IsVisible = true;
        NoticeActions.IsVisible = true;
    }

    /// <summary>Lines behind the catalogue brought back to its price by the post; a refused line is told.</summary>
    private async void OnReprice(object? sender, RoutedEventArgs e) => await GuardAsync(RepriceButton, async () =>
    {
        SaleRepriced done = await Cart.RepriceBehindAsync();
        if (done.Refused is { } refused) ShowMessage(refused, error: true);
        else if (done.Repriced > 0) ShowNotice(StoreItems.Repriced(Lang), string.Empty, problem: false);
    });

    /// <summary>The sale's read wait, only one at a time, on the shown cart.</summary>
    private void FollowExpect()
    {
        if (!_shown) return;
        string cartId = Cart.CartId;
        if (_expect is not null && _expectedCartId == cartId) return;
        StopExpect();
        _expectedCartId = cartId;
        _expect = Screen.ExpectSale(cartId, OnFeedAsync);
    }

    private void StopExpect()
    {
        _expect?.Dispose();
        _expect = null;
        _expectedCartId = null;
    }

    /// <summary>Input state (announced quantity) or read received by the sale's wait.</summary>
    private async Task OnFeedAsync(ScanFeed item)
    {
        if (item.ItemCase == ScanFeed.ItemOneofCase.State)
        {
            ShowNextQuantity(item.State.NextQuantity);
        }
        else if (item.Read is { } read)
        {
            await OnScannedAsync(read);
            _matchesShown = read.Matches.Count > 0;
            ShowCatalogOrShowcase();
        }
    }

    /// <summary>A read comes back through the call and through the wait: it is handled only once.</summary>
    private bool Fresh(ScanResult read)
    {
        if (read.ScanId.Length == 0) return true;
        if (!_scanSeen.Add(read.ScanId)) return false;
        _scanOrder.Enqueue(read.ScanId);
        if (_scanOrder.Count > RememberedScans) _scanSeen.Remove(_scanOrder.Dequeue());
        return true;
    }

    /// <summary>
    /// What the read designates. The product is already in the cart (the post puts it there); it lacks a detail, we ask for it.
    /// Reservation in progress: resumed into the cart, frozen. Receipt: its invoice opens. Customer, card or coupon: applied
    /// to the sale. An input that designates several items shows them. An unknown code waits for its notice, published by the
    /// post.
    /// </summary>
    private async Task OnScannedAsync(ScanResult read)
    {
        if (!Fresh(read)) return;
        ShowNextQuantity(read.NextQuantity);
        Cart.Show(read.Cart);
        bool card = CardSale.IsCardRead(read);
        if (!card)
        {
            foreach (Notice notice in read.Notices) ShowNotice(notice.Message, notice.PluginCode, notice.Level is NoticeLevel.Warning or NoticeLevel.Error);
        }
        if (read.Matches.Count > 0)
        {
            // The scan's choices prevail: a search of the input sent before Enter does not replace them when it returns.
            _searches.Invalidate();
            _found = read.Matches;
            _foundTotal = read.Matches.Count;
            ShowPane(cards: false);
            ShowProducts();
            return;
        }
        if (!read.Found)
        {
            if (read.Type == ScanType.Product && read.Online && read.Code.Length > 0)
            {
                _unknownProduct = true;
                if (_shownNotice == "scan_not_found" && NoticeBanner.IsVisible) ShowUnknownActions();
            }
            return;
        }
        if (card)
        {
            await SellCardFromCatalogAsync(read.Product.Product.ProductId);
            return;
        }
        switch (read.DesignatesCase)
        {
            case ScanResult.DesignatesOneofCase.Product when read.Question is not null:
            case ScanResult.DesignatesOneofCase.Customer or ScanResult.DesignatesOneofCase.Card or ScanResult.DesignatesOneofCase.Discount:
                await RunAsync(() => ApplyScanAsync(read));
                break;
            case ScanResult.DesignatesOneofCase.Product when read.Product.NeedsDetails:
                await AskItemDetailsAsync(read.Product.Product, forgetAnnounced: false);
                break;
            case ScanResult.DesignatesOneofCase.Receipt when read.Receipt.OpenReservation:
                await RunAsync(() => Cart.ResumeReservationAsync(read.Receipt.TransactionId));
                break;
            case ScanResult.DesignatesOneofCase.Receipt when Shell is { } shell && ContractIds.TryGuid(read.Receipt.TransactionId, out Guid sale):
                await shell.ShowInvoiceAsync(sale);
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Read applied to the sale by the post (<c>ScanService.ApplyToCart</c>): customer or card attached, coupon set, item for
    /// which an extension asked an answer. The success notice is built here.
    /// </summary>
    private async Task ApplyScanAsync(ScanResult read)
    {
        string? cartId = await Cart.EnsureAsync();
        if (cartId is null) return;
        ScanApplyRequest request = new() { CartId = cartId, Code = read.Code, Source = read.Source, DefaultType = ScanType.Product };
        if (read.Question is { } asked)
        {
            if (await AskAsync(asked) is not { } first)
            {
                await Cart.DropQuestionAsync();
                return;
            }
            request.Answers[asked.Code] = first;
        }
        while (true)
        {
            ScanResult applied = await _core.ApplyScanAsync(request);
            Cart.Show(applied.Cart);
            foreach (Notice notice in applied.Notices) ShowNotice(notice.Message, notice.PluginCode, notice.Level is NoticeLevel.Warning or NoticeLevel.Error);
            if (applied.Question is not { } question)
            {
                if (Applied(applied) is { } done) ShowNotice(done, string.Empty, problem: false);
                return;
            }
            if (await AskAsync(question) is not { } value)
            {
                await Cart.DropQuestionAsync();
                return;
            }
            request.Answers[question.Code] = value;
        }
    }

    /// <summary>Success notice of an applied read, in the register's words; null for an item.</summary>
    private string? Applied(ScanResult applied) => applied.DesignatesCase switch
    {
        ScanResult.DesignatesOneofCase.Customer => L($"{applied.Customer.Customer?.DisplayName} rattaché à la vente.", $"{applied.Customer.Customer?.DisplayName} linked to the sale."),
        ScanResult.DesignatesOneofCase.Card => L($"{applied.Card.Owner?.DisplayName} rattaché à la vente.", $"{applied.Card.Owner?.DisplayName} linked to the sale."),
        ScanResult.DesignatesOneofCase.Discount => L($"Coupon {applied.Discount.CouponCode} : {applied.Discount.Discount?.DisplayName}.", $"Coupon {applied.Discount.CouponCode}: {applied.Discount.Discount?.DisplayName}."),
        _ => null,
    };

    /// <summary>
    /// Categories and first page of items read together, in the post's language; at the salon, only its services' categories.
    /// The Sale screen leaves their items to the top tabs (bookable services, rentals).
    /// </summary>
    private async Task<bool> LoadCatalogAsync()
    {
        try
        {
            _individualSale = await PetReference.IndividualSaleProductsAsync(Screen);
        }
        catch (RpcException)
        {
            // The extension's records unreadable: the shop window shows everything; the engine still refuses the add without the animal.
        }
        try
        {
            Task<ListCategoriesResponse> categories = _core.CategoriesAsync();
            Task<SearchProductsResponse> products = SearchAsync(null);
            Task<Dictionary<string, int>> cardCategories = CardSale.CategoriesAsync(Screen);
            Task<List<Product>> menu = _productKind is null ? CounterItems.MenuAsync(Screen) : Task.FromResult<List<Product>>([]);
            await Task.WhenAll(categories, products, cardCategories, menu);
            HashSet<string> sold = [.. (await products).Items.Select(p => p.CategoryId)];
            Dictionary<string, int> cards = await cardCategories;
            HashSet<string> tabOnly = CounterItems.TabOnlyCategories(await menu);
            ShowCategories([.. (await categories).Items.Where(c => StoreItems.Holds(c) && !CardSale.OnlyCards(c, cards)
                && CounterItems.Chip(c, tabOnly) && (_productKind is null || sold.Contains(c.CategoryId)))]);
            return true;
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
            return false;
        }
    }

    /// <summary>Category chips: « Tout », then each one; they wrap when the shop window is narrow.</summary>
    private void ShowCategories(List<Category> categories)
    {
        Categories.Children.Clear();
        AddChip(null, L("Tout", "All"));
        foreach (Category category in categories) AddChip(category.CategoryId, category.DisplayName);

        void AddChip(string? id, string label)
        {
            ToggleButton chip = new() { Classes = { "chip" }, Content = label, IsChecked = _categoryId == id, Tag = id };
            chip.Click += async (_, _) => await ChooseCategoryAsync(id);
            Categories.Children.Add(chip);
        }
    }

    private async Task ChooseCategoryAsync(string? id)
    {
        _categoryId = id;
        foreach (ToggleButton chip in Categories.Children.OfType<ToggleButton>()) chip.IsChecked = (string?)chip.Tag == id;
        // A category shows its items, even when touched from the Cards tab.
        ShowPane(cards: false);
        await LoadProductsAsync();
    }

    private async Task LoadProductsAsync(string? query = null)
    {
        try
        {
            await SearchAsync(query);
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
        }
    }

    /// <summary>Catalogue search (the post's kind, menu items); an answer overtaken by a more recent one is ignored.</summary>
    private async Task<SearchProductsResponse> SearchAsync(string? query)
    {
        int searched = _searches.Begin();
        SearchProductsResponse page = await _core.SearchAsync(query, _categoryId, _productKind, PageSize);
        if (!_searches.IsCurrent(searched)) return page;
        long total = page.PageInfo?.TotalItems ?? -1;
        _found = page.Items;
        _foundTotal = total > page.Items.Count ? total : page.Items.Count;
        ShowProducts();
        return page;
    }

    /// <summary>
    /// Shop window tiles: the kind the post sells, never a store card (Cards tab), an animal (Adoption tab), nor, at the Sale
    /// screen, an item of a top tab.
    /// </summary>
    private void ShowProducts()
    {
        List<Product> products = [.. _found.Where(p => p.ProductKind != "system" && !CardSale.IsCard(p) && !_individualSale.Contains(p.ProductId)
            && (_productKind is null ? !CounterItems.OwnTab(p) : p.ProductKind == _productKind))];
        foreach (Product seen in _found.Where(p => !string.IsNullOrWhiteSpace(p.ImageUrl))) _imageOf[seen.ProductId] = seen.ImageUrl;
        Tiles.ItemsSource = products.Select(TileOf).ToList();
        FoundText.Text = products.Count == 0
            ? L("Aucun article.", "No items.")
            : _foundTotal > _found.Count
                ? string.Create(Lang.Culture, $"{_found.Count} {L("articles affichés sur", "items shown out of")} {_foundTotal}{L(" : précisez la recherche.", ": refine the search.")}")
                : null;
        FoundText.IsVisible = FoundText.Text is not null;
    }

    private SaleTile TileOf(Product product)
    {
        decimal units = InCart(product);
        string? inCart = units > 0 ? L($"{AmountOf(product, units)} au panier", $"{AmountOf(product, units)} in cart") : null;
        string? image = string.IsNullOrWhiteSpace(product.ImageUrl) ? null : product.ImageUrl;
        return new SaleTile(product, ItemText.Name(product.DisplayName), product.Sku, PriceLabel(product), image,
            TileArt.Back(product.BackColor) ?? (IBrush?)this.FindResource(ActualThemeVariant, "PhotoBrush"), inCart);
    }

    private string AmountOf(Product product, decimal units)
        => units.ToString("0.###", Lang.Culture) + (string.IsNullOrEmpty(product.SaleUnit) ? string.Empty : " " + product.SaleUnit);

    /// <summary>The « au panier » chips follow the cart without reading the catalogue again.</summary>
    private void RefreshTiles()
    {
        if (Tiles.ItemsSource is List<SaleTile> tiles) Tiles.ItemsSource = tiles.Select(t => TileOf(t.Product)).ToList();
    }

    /// <summary>Tile price: the engine's current one (<c>price_now</c>, otherwise the reference price), per unit for bulk.</summary>
    private string PriceLabel(Product product) => product.PricingKind switch
    {
        PricingKind.Variable => L("Prix libre", "Open price"),
        _ => string.IsNullOrEmpty(product.SaleUnit)
            ? Screen.Format.Money(product.PriceNow ?? product.BasePrice)
            : Screen.Format.Money(product.PriceNow ?? product.BasePrice) + " / " + product.SaleUnit,
    };

    /// <summary>Touched tile: the item goes into the cart (the announced quantity multiplies it), or its dialog asks for what is missing.</summary>
    private async void OnTile(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is SaleTile tile) await OfferAsync(tile.Product);
    }

    private async Task OfferAsync(Product product)
    {
        if (CardSale.IsCard(product)) await SellCardFromCatalogAsync(product.ProductId);
        else if (product.NeedsDetails.Count > 0) await AskItemDetailsAsync(product, forgetAnnounced: true);
        else await RunAsync(() => AddAsync(new AddItemRequest { ProductId = product.ProductId, TakeAnnouncedQuantity = true }));
        // Tile touched in a shop window filtered by the input: the field empties and the shop window comes back whole.
        if (ScanBox.Text is { Length: > 0 } || _matchesShown)
        {
            ClearScanBox();
            _matchesShown = false;
            ShowCatalogOrShowcase();
            await LoadProductsAsync();
        }
    }

    /// <summary>Tile of the Cards tab: the card and its tier go into the cart.</summary>
    private Task SellCardTileAsync(CustomerCardOffer offer, CustomerCardTier tier) => RunAsync(async () =>
    {
        if (await SellCardAsync(offer.ProductId, tier.TierId) is { } refused) ShowMessage(refused, error: true);
    });

    /// <summary>Card touched or read in the catalogue: its refusal is told in the banner.</summary>
    private Task SellCardFromCatalogAsync(string productId) => RunAsync(async () =>
    {
        if (await SellCardAsync(productId) is { } refused) ShowMessage(refused, error: true);
    });

    /// <summary>
    /// Store card: it goes into the cart through the card sale (<see cref="CardSale"/>), with its purchase grid's tier, asked
    /// if there are several; the card is created at payment. Returns what prevents the sale (not on sale here, role, customer
    /// required), null when it goes into the cart or the choice is abandoned.
    /// </summary>
    private async Task<string?> SellCardAsync(string productId, string? chosenTierId = null)
    {
        if (_nextQuantity is not null) await ForgetAnnouncedAsync();
        CustomerCardOffer? offer = await CardSale.OfferAsync(Screen, productId);
        string? refused = CardSale.Check(offer, Current?.MemberId) switch
        {
            CardSaleProblem.NotForSale => L("Cette carte n'est pas en vente à ce poste.", "This card is not for sale at this register."),
            CardSaleProblem.NotAllowed => L("Votre rôle ne permet pas de vendre cette carte : demandez à un gérant.", "Your role cannot sell this card: ask a manager."),
            CardSaleProblem.NeedsCustomer => L("Cette carte va à un client : choisissez d'abord le client de la vente.", "This card goes to a customer: choose the customer of the sale first."),
            _ => null,
        };
        if (refused is not null || offer is null) return refused;
        if (chosenTierId is not null && !offer.PurchaseTiers.Any(t => t.TierId == chosenTierId))
        {
            return L("Ce montant n'est plus offert : choisissez de nouveau dans l'onglet Cartes.", "This amount is no longer offered: choose again in the Cards tab.");
        }
        string? tierId = chosenTierId ?? (offer.PurchaseTiers.Count == 1
            ? offer.PurchaseTiers[0].TierId
            : await InteractionChoiceDialog.ShowAsync(Context, CardSale.TierQuestion(Screen, offer,
                L("Choisissez le montant : la carte est créée au paiement de la vente.", "Choose the amount: the card is created when the sale is paid.")), null));
        if (tierId is null) return null;
        if (await CardSale.SellAsync(Cart, offer, tierId))
        {
            ShowNotice(L("Carte au panier : elle sera créée au paiement de la vente.", "Card in the cart: it will be created when the sale is paid."), string.Empty, problem: false);
        }
        return null;
    }

    /// <summary>Add to the cart, created if needed; an extension's question is asked and the add is replayed.</summary>
    private Task<CartResponse?> AddAsync(AddItemRequest item) => _core.AddAsync(item);

    private async void OnAdd(object? sender, RoutedEventArgs e) => await SubmitScanAsync();

    private async void OnScanKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await SubmitScanAsync();
    }

    /// <summary>
    /// A code typed by hand comes in through the same door as a code read by a device (<c>ScanService.Submit</c>, source
    /// MANUAL): the post validates it and sends it to the screen's wait. « 12* » announces the quantity of the next item; a
    /// name searches the items of the kind the post sells.
    /// </summary>
    private async Task SubmitScanAsync()
    {
        string code = ScanBox.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code)) return;
        _filterTimer.Stop();
        // A search of the typing already sent is stale from now on.
        _searches.Invalidate();
        string before = SaleShowcase.Fingerprint(Current);
        ClearScanBox();
        HideNotice();
        try
        {
            ScanResult read = await _core.SubmitScanAsync(code, _productKind);
            await OnScannedAsync(read);
            _matchesShown = read.Matches.Count > 0;
            ShowCatalogOrShowcase();
            // Item added: the shop window filtered by the input comes back whole; a search by name keeps its filter.
            if (SaleShowcase.Restores(read, before, SaleShowcase.Fingerprint(Current))) await LoadProductsAsync();
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
        }
        FocusScan();
    }

    /// <summary>
    /// The shop window follows the input: after a short pause in typing, a name of at least two letters filters the items; an
    /// empty field puts them all back. « 12* » is ignored.
    /// </summary>
    private void OnScanChanged(object? sender, TextChangedEventArgs e)
    {
        string text = ScanBox.Text ?? string.Empty;
        if (text == _filterText) return;
        _filterText = text;
        _matchesShown = false;
        _filterTimer.Stop();
        _filterTimer.Start();
    }

    /// <summary>Empties the field without filtering: the notice of the change arrives after this code has run.</summary>
    private void ClearScanBox()
    {
        _filterTimer.Stop();
        _filterText = string.Empty;
        ScanBox.Text = string.Empty;
    }

    private async Task FilterAsync()
    {
        string text = ScanBox.Text ?? string.Empty;
        int star = text.IndexOf('*', StringComparison.Ordinal);
        string query = (star >= 0 ? text[(star + 1)..] : text).Trim();
        ShowCatalogOrShowcase();
        if (query.Length is > 0 and < 2) return;
        ShowPane(cards: false);
        await LoadProductsAsync(query.Length == 0 ? null : query);
    }

    /// <summary>Another tab's shop window (Adoption) gives way to the items found while a name is typed.</summary>
    private void ShowCatalogOrShowcase()
    {
        if (ShowcaseHost.Content is null) return;
        bool searching = ScanBox.Text is { Length: > 0 } || _matchesShown;
        ShowcaseHost.IsVisible = !searching;
        TilesScroll.IsVisible = searching;
        FoundText.IsVisible = searching && FoundText.Text is not null;
    }

    private void OnItemsPane(object? sender, RoutedEventArgs e) => ShowPane(cards: false);

    private void OnCardsPane(object? sender, RoutedEventArgs e) => ShowPane(cards: true);

    /// <summary>Catalogue pane: items, or store cards.</summary>
    private void ShowPane(bool cards)
    {
        ItemsPane.IsChecked = !cards;
        CardsPane.IsChecked = cards;
        Categories.IsVisible = !cards;
        if (ShowcaseHost.Content is not null) return;
        TilesScroll.IsVisible = !cards;
        CardsHost.IsVisible = cards;
        if (cards) _ = _cards.LoadAsync();
    }

    private void ShowNextQuantity(Quantity? next)
    {
        _nextQuantity = next;
        NextQuantity.IsVisible = next is not null;
        NextQuantity.Content = next is null ? null : "x" + Screen.Format.Quantity(next, null);
    }

    /// <summary>The announced quantity (« 12* ») is forgotten with one touch on its badge.</summary>
    private async void OnForgetNextQuantity(object? sender, RoutedEventArgs e)
    {
        await ForgetAnnouncedAsync();
        FocusScan();
    }

    private async Task ForgetAnnouncedAsync()
    {
        try
        {
            ScanInputState state = await _core.ForgetNextQuantityAsync();
            ShowNextQuantity(state.NextQuantity);
        }
        catch (RpcException ex)
        {
            ShowMessage(Screen.Explain(ex), error: true);
        }
    }

    /// <summary>
    /// The post asks for a detail (weight, open price, rental): it is entered and the add goes with it.
    /// <paramref name="forgetAnnounced"/>: the announced quantity does not apply to this item.
    /// </summary>
    private async Task AskItemDetailsAsync(Product product, bool forgetAnnounced)
    {
        if (forgetAnnounced && _nextQuantity is not null) await ForgetAnnouncedAsync();
        await RunAsync(async () =>
        {
            if (await ItemDetails.AskAsync(Context, product) is { } add) await AddAsync(add);
        });
    }

    /// <summary>
    /// An information notice clears by itself; a refusal stays until the next gesture. An unknown item offers the search by
    /// name and, if the post has one, the open-price miscellaneous item.
    /// </summary>
    private void ShowNotice(string message, string code, bool problem)
    {
        ShowMessage(message, problem);
        _shownNotice = code;
        if (code == "scan_not_found" && _unknownProduct) ShowUnknownActions();
        _unknownProduct = false;
        if (!problem) _noticeTimer.Start();
    }

    /// <summary>Gestures for an unknown item: search by name, or the miscellaneous item when the post sells one.</summary>
    private async void ShowUnknownActions()
    {
        _unknownProduct = false;
        NoticeActions.IsVisible = true;
        SearchByNameButton.IsVisible = true;
        try
        {
            MiscItemButton.IsVisible = (await Cart.ConfigAsync()).MiscItemSku.Length > 0;
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
        }
    }

    /// <summary>The notice shows under the scan field and at the bottom of the cart, where the eye is after a gesture.</summary>
    private void ShowMessage(string message, bool error)
    {
        _noticeTimer.Stop();
        _shownNotice = string.Empty;
        NoticeText.Text = message;
        NoticeBanner.Classes.Set("ok", !error);
        NoticeBanner.IsVisible = true;
        NoticeActions.IsVisible = false;
        SearchByNameButton.IsVisible = false;
        MiscItemButton.IsVisible = false;
        RepriceButton.IsVisible = false;
        CartNoticeText.Text = message;
        CartNotice.Classes.Set("ok", !error);
        CartNotice.IsVisible = true;
    }

    private void HideNotice()
    {
        NoticeBanner.IsVisible = false;
        CartNotice.IsVisible = false;
    }

    private void OnSearchByName(object? sender, RoutedEventArgs e)
    {
        HideNotice();
        FocusScan();
    }

    /// <summary>The post's miscellaneous item (<c>PostConfig.misc_item_sku</c>), at an open price: its dialog asks for the price.</summary>
    private async void OnMiscItem(object? sender, RoutedEventArgs e) => await GuardAsync(MiscItemButton, async () =>
    {
        string sku = (await Cart.ConfigAsync()).MiscItemSku;
        Product product = await _core.ItemBySkuAsync(sku);
        await OfferAsync(product);
    });

    /// <summary>Gesture that goes to the server or opens a dialog: its button stays greyed out during the call.</summary>
    private async Task GuardAsync(Control button, Func<Task> action)
    {
        if (!button.IsEnabled) return;
        button.IsEnabled = false;
        try
        {
            await RunAsync(action);
        }
        finally
        {
            button.IsEnabled = true;
            Refresh();
        }
    }

    /// <summary>Gesture on the sale: a refusal is told in the banner; a price refusal makes the tiles be read again.</summary>
    private async Task RunAsync(Func<Task> action)
    {
        HideNotice();
        try
        {
            await action();
        }
        catch (RpcException ex)
        {
            if (StoreItems.PricesStale(ex)) _ = OnStoreChangedAsync(StoreItems.Stale);
            ShowMessage(Screen.Explain(ex), error: true);
        }
        FocusScan();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopExpect();
            _noticeTimer.Stop();
            _filterTimer.Stop();
            Cart.Changed -= OnCartChanged;
            Cart.Noticed -= OnNoticed;
            // The sale's questions no longer open over a closed tab.
            if (Cart.Ask == (Func<Interaction, Task<string?>>)AskAsync) Cart.Ask = static _ => Task.FromResult<string?>(null);
            _payment.Dispose();
            _receipt.Dispose();
            _cards.Dispose();
        }
        base.Dispose(disposing);
    }
}
