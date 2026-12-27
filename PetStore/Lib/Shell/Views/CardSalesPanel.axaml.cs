using Avalonia.Controls;
using Avalonia.Layout;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>The store's cards on sale at the post (<c>CustomerCardService.ListCardOffers</c>), read at first opening.</summary>
public partial class CardSalesPanel : PosView
{
    private readonly Func<CustomerCardOffer, CustomerCardTier, Task> _sell;
    private bool _loaded;
    private bool _busy;

    /// <param name="sell">Sale of the touched card and tier, by the sale screen (notices and refusals in its banner).</param>
    public CardSalesPanel(PosContext context, Func<CustomerCardOffer, CustomerCardTier, Task> sell) : base(context)
    {
        _sell = sell;
        InitializeComponent();
    }

    public async Task LoadAsync()
    {
        if (_loaded) return;
        Status.Text = L("Lecture des cartes en vente…", "Reading the cards for sale…");
        List<CustomerCardOffer> offers;
        try
        {
            offers = [.. await CardSale.SellableAsync(Screen)];
        }
        catch (RpcException ex)
        {
            Status.Text = Screen.Explain(ex);
            return;
        }
        _loaded = true;
        Status.Text = offers.Count == 0 ? L("Aucune carte n'est en vente à ce poste.", "No card is for sale at this register.") : null;
        Status.IsVisible = Status.Text is not null;
        foreach (CustomerCardOffer offer in offers)
        {
            foreach (CustomerCardTier tier in offer.PurchaseTiers) Tiles.Children.Add(Tile(offer, tier));
        }
    }

    /// <summary>A tier's tile: card name, tier, price as a medal.</summary>
    private Button Tile(CustomerCardOffer offer, CustomerCardTier tier)
    {
        StackPanel texts = new() { Margin = new Avalonia.Thickness(14, 12), Spacing = 6 };
        texts.Children.Add(new TextBlock { Text = offer.DisplayName, FontWeight = Avalonia.Media.FontWeight.Bold, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        if (tier.Label.Length > 0 && tier.Label != offer.DisplayName) texts.Children.Add(new TextBlock { Text = tier.Label, Classes = { "muted" } });
        Border price = new() { Classes = { "price" }, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Avalonia.Thickness(0, 4, 0, 0), Child = new TextBlock { Text = Screen.Format.Money(tier.Price) } };
        texts.Children.Add(price);
        Button tile = new() { Classes = { "tile" }, Content = texts };
        tile.Click += async (_, _) =>
        {
            // One gesture at a time: a double touch does not sell two cards.
            if (_busy) return;
            _busy = true;
            try
            {
                await _sell(offer, tier);
            }
            finally
            {
                _busy = false;
            }
        };
        return tile;
    }
}
