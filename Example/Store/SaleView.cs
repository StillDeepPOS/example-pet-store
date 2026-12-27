using SimplePetStore.Core;
using SimplePetStore.Forms;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Store;

/// <summary>The Sale tab of the register: the supplies of the catalog, by category or by search, added to the cart.</summary>
[RequiresPermission("sales.create_cart")]
internal sealed class SaleView : UserControl
{
    private readonly StillDeepPost _post;
    private readonly ComboBox _categories = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, DisplayMember = nameof(Category.DisplayName) };
    private readonly TextBox _search = new() { Width = 220 };
    private readonly ListView _products = Ui.List((Lang.T("Article", "Item"), 320), ("SKU", 120), (Lang.T("Prix", "Price"), 110));

    public SaleView(StillDeepPost post)
    {
        _post = post;
        Button searchButton = Ui.Button(Lang.T("Chercher", "Search"), OnSearch);
        FlowLayoutPanel saleTop = Ui.Row(new Label { Text = Lang.T("Catégorie", "Category"), AutoSize = true, Padding = new Padding(0, 6, 0, 0) },
            _categories, _search, searchButton);
        FlowLayoutPanel saleBottom = Ui.Row(Ui.Button(Lang.T("Ajouter au panier", "Add to cart"), OnAddProduct));
        saleBottom.Dock = DockStyle.Bottom;
        Controls.Add(_products);
        Controls.Add(saleTop);
        Controls.Add(saleBottom);
        _products.DoubleClick += OnAddProduct;
        _categories.SelectedIndexChanged += OnSearch;
        _search.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) OnSearch(s, e);
        };
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await Ui.RunAsync(_post, null, async () =>
        {
            List<Category> categories = [new Category { DisplayName = Lang.T("Toutes", "All") }, .. await _post.Catalog.CategoriesAsync()];
            _categories.DataSource = categories;
        });
    }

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
}
