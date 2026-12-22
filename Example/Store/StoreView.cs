using SimplePetStore.Core;
using SimplePetStore.Forms;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace SimplePetStore.Store;

/// <summary>
/// The register's work screen: three tabs, Sale (supplies from the catalog), Adoption (animals waiting for a family) and
/// Grooming (the salon's appointments), and the cart on the right, shared by all: an adoption or a grooming is paid with
/// the supplies, in the same sale.
/// </summary>
internal sealed class StoreView : UserControl
{
    private readonly StillDeepPost _post;
    private Transaction? _shownSale;

    // Sale tab
    private readonly ComboBox _categories = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, DisplayMember = nameof(Category.DisplayName) };
    private readonly TextBox _search = new() { Width = 220 };
    private readonly ListView _products = Ui.List((Lang.T("Article", "Item"), 320), ("SKU", 120), (Lang.T("Prix", "Price"), 110));

    // Adoption tab
    private readonly ListView _animals = Ui.List((Lang.T("Nom", "Name"), 160), (Lang.T("Sexe", "Sex"), 70), (Lang.T("Âge", "Age"), 110),
        (Lang.T("Frais", "Fee"), 90), (Lang.T("État", "Status"), 300));

    public StoreView(StillDeepPost post)
    {
        _post = post;

        TabPage sale = new(Lang.T("Vente", "Sale"));
        Button searchButton = Ui.Button(Lang.T("Chercher", "Search"), OnSearch);
        FlowLayoutPanel saleTop = Ui.Row(new Label { Text = Lang.T("Catégorie", "Category"), AutoSize = true, Padding = new Padding(0, 6, 0, 0) },
            _categories, _search, searchButton);
        FlowLayoutPanel saleBottom = Ui.Row(Ui.Button(Lang.T("Ajouter au panier", "Add to cart"), OnAddProduct));
        saleBottom.Dock = DockStyle.Bottom;
        sale.Controls.Add(_products);
        sale.Controls.Add(saleTop);
        sale.Controls.Add(saleBottom);
        _products.DoubleClick += OnAddProduct;
        _categories.SelectedIndexChanged += OnSearch;
        _search.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) OnSearch(s, e);
        };

        TabPage adoption = new(Lang.T("Adoption", "Adoption"));
        FlowLayoutPanel adoptionBottom = Ui.Row(Ui.Button(Lang.T("Adopter", "Adopt"), OnAdopt), Ui.Button(Lang.T("Actualiser", "Refresh"), OnRefreshAnimals));
        adoptionBottom.Dock = DockStyle.Bottom;
        adoption.Controls.Add(_animals);
        adoption.Controls.Add(adoptionBottom);
        _animals.DoubleClick += OnAdopt;

        TabControl tabs = new() { Dock = DockStyle.Fill };
        tabs.TabPages.Add(sale);
        tabs.TabPages.Add(adoption);
        TabPage grooming = new(Lang.T("Toilettage", "Grooming"));
        grooming.Controls.Add(new GroomingView(post) { Dock = DockStyle.Fill });
        tabs.TabPages.Add(grooming);
        Controls.Add(tabs);
        Controls.Add(new CartPanel(post) { Dock = DockStyle.Right });

        // The adoption list shows « in this sale » as the cart changes.
        post.Sale.Changed += ShowAnimalStates;
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await Ui.RunAsync(_post, null, async () =>
        {
            List<Category> categories = [new Category { DisplayName = Lang.T("Toutes", "All") }, .. await _post.Catalog.CategoriesAsync()];
            _categories.DataSource = categories;
        });
        await LoadAnimalsAsync();
    }

    // ---- Sale tab -----------------------------------------------------------------------------------------------------

    private async void OnSearch(object? sender, EventArgs e)
    {
        string categoryId = (_categories.SelectedItem as Category)?.CategoryId ?? string.Empty;
        await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<Product> products = await _post.Catalog.ProductsAsync(categoryId, _search.Text.Trim());
            _products.BeginUpdate();
            _products.Items.Clear();
            foreach (Product product in products)
            {
                _products.Items.Add(new ListViewItem([product.DisplayName, product.Sku, _post.Catalog.PriceText(product)]) { Tag = product });
            }
            _products.EndUpdate();
        });
    }

    private async void OnAddProduct(object? sender, EventArgs e)
    {
        if (Ui.Selected<Product>(_products) is not { } product) return;
        Money? price = null;
        if (product.PricingKind == PricingKind.Variable)
        {
            // Open price: the employee types it, the register checks it.
            string? typed = TextDialog.Ask(this, Lang.T($"Prix de « {product.DisplayName} »", $"Price of \"{product.DisplayName}\""), string.Empty);
            if (typed is null) return;
            if (!_post.Format.TryParseNumber(typed, out decimal amount) || amount <= 0)
            {
                Ui.Error(Lang.T($"« {typed} » n'est pas un montant valide.", $"\"{typed}\" is not a valid amount."));
                return;
            }
            price = new Money { Cents = StillDeep.Intelligence.Client.ScreenFormat.ToCents(amount) };
        }
        await Ui.RunAsync(_post, sender as Control, () => _post.Sale.AddProductAsync(product.ProductId, price));
    }

    // ---- Adoption tab -------------------------------------------------------------------------------------------------

    private async void OnRefreshAnimals(object? sender, EventArgs e) => await LoadAnimalsAsync();

    private async Task LoadAnimalsAsync()
        => await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<PetView> animals = await _post.Adoption.AnimalsAsync();
            _animals.BeginUpdate();
            _animals.Items.Clear();
            foreach (PetView animal in animals.Where(a => !a.IsAdopted))
            {
                string fee = animal.SalePriceCents is { } cents ? _post.Format.Cents(cents) : string.Empty;
                _animals.Items.Add(new ListViewItem([animal.Name, SexText(animal.Sex), _post.Adoption.AgeText(animal), fee, string.Empty]) { Tag = animal });
            }
            _animals.EndUpdate();
            ShowAnimalStates();
        });

    /// <summary>The Status column: what Pets says about each animal right now. A sale just paid reloads the list (adopted animals leave it).</summary>
    private async void ShowAnimalStates()
    {
        if (_post.Sale.LastSale is { } sold && !ReferenceEquals(sold, _shownSale))
        {
            _shownSale = sold;
            await LoadAnimalsAsync();
            return;
        }
        foreach (ListViewItem row in _animals.Items)
        {
            if (row.Tag is PetView animal) row.SubItems[4].Text = StateText(animal);
        }
    }

    /// <summary>The sex code of the Pets record (« male », « female »), in the screen language.</summary>
    private static string SexText(string? code) => code switch
    {
        "male" => Lang.T("Mâle", "Male"),
        "female" => Lang.T("Femelle", "Female"),
        _ => code ?? string.Empty,
    };

    private string StateText(PetView animal)
    {
        if (_post.Adoption.InCart(animal)) return Lang.T("Dans cette vente", "In this sale");
        return _post.Adoption.Block(animal) switch
        {
            PetAdoptionBlock.None => Lang.T("Prêt à adopter", "Ready for adoption"),
            PetAdoptionBlock.HeldBySale => Lang.T("Dans une vente en cours sur un poste", "In a sale in progress on a register"),
            PetAdoptionBlock.NotReady => Lang.T($"Prêt à partir le {animal.ReadyOn:d}", $"Ready to leave on {animal.ReadyOn:d}"),
            PetAdoptionBlock.FeeMissing => Lang.T("Frais d'adoption à renseigner sur la fiche", "Adoption fee missing on the record"),
            PetAdoptionBlock.Adopted => Lang.T("Déjà adopté", "Already adopted"),
            _ => Lang.T("Pas à l'adoption", "Not for adoption"),
        };
    }

    /// <summary>
    /// Adopting needs a customer on the sale (Pets requires one): it is chosen first when the sale has none. Then the animal
    /// goes into the cart; Pets holds it for this sale until the sale is paid or cancelled.
    /// </summary>
    private async void OnAdopt(object? sender, EventArgs e)
    {
        if (Ui.Selected<PetView>(_animals) is not { } animal || _post.Adoption.InCart(animal)) return;
        if (_post.Adoption.Block(animal) != PetAdoptionBlock.None)
        {
            Ui.Info(StateText(animal));
            return;
        }
        if (_post.Sale.Current is not { MemberId.Length: > 0 })
        {
            if (CustomerDialog.Choose(FindForm(), _post) is not { } adopter) return;
            if (!await Ui.RunAsync(_post, null, () => _post.Sale.SetCustomerAsync(adopter.MemberId))) return;
        }
        await Ui.RunAsync(_post, sender as Control, () => _post.Adoption.AdoptAsync(animal));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _post.Sale.Changed -= ShowAnimalStates;
        base.Dispose(disposing);
    }
}
