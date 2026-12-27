using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Receipt of the sale or reservation that just went, above the next sale: the register waits for no gesture to start
/// again (no « Nouvelle vente » button). It tells the invoice, the change to give and what the printer really accepted
/// (<c>GetSalePrints</c>), shows an adoption's contract as a demo print (<see cref="AdoptionContractWindow"/>), and
/// reprints through the post (<c>ReceiptService.EmitReceipt</c>). It clears at the first item of the next sale or at the
/// cross.
/// </summary>
public partial class SaleReceipt : PosView
{
    /// <summary>Sale or reservation already tracked: its print is not started again at every change.</summary>
    private string _followed = string.Empty;

    /// <summary>The post prints its receipts; the last sale's original has printed (duplicate possible).</summary>
    private bool _printsReceipts;
    private bool _duplicate;
    private bool _busy;
    private bool _error;
    private string? _message;

    /// <summary>Every call this screen makes to the POS core (SaleReceipt.Core.cs).</summary>
    private readonly SaleReceiptCore _core;

    public SaleReceipt(PosContext context) : base(context)
    {
        _core = new SaleReceiptCore(context.Screen);
        InitializeComponent();
        ChangeCaption.Text = L("Monnaie à rendre", "Change due");
        ReprintButton.Content = L("Réimprimer", "Reprint");
        GiftButton.Content = L("Reçu-cadeau", "Gift receipt");
        DuplicateButton.Content = L("Duplicata", "Duplicate");
        ToolTip.SetTip(CloseButton, L("Ranger le reçu", "Put the receipt away"));
        Cart.Changed += OnCartChanged;
        _ = ReadPrintingAsync();
    }

    private async Task ReadPrintingAsync()
    {
        try
        {
            _printsReceipts = (await Cart.PrintingAsync()).PrintsReceipts;
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
        }
    }

    private void OnCartChanged() => Dispatcher.UIThread.Post(async () =>
    {
        if (Cart.LastSale is { } sale && sale.TransactionId != _followed)
        {
            _followed = sale.TransactionId;
            await SoldAsync(sale);
        }
        else if (Cart.LastReservation is { } reserved && reserved.TransactionId != _followed)
        {
            _followed = reserved.TransactionId;
            _duplicate = false;
            Show(null, error: false);
            await FollowReservationPrintsAsync(reserved.TransactionId);
        }
        Render();
    });

    /// <summary>What the receipt shows, read again from the post's sale; hidden without a paid sale or a reservation.</summary>
    private void Render()
    {
        Transaction? sold = Cart.LastSale;
        SaleReserved? reserved = Cart.LastReservation;
        IsVisible = sold is not null || reserved is not null;
        if (!IsVisible) return;
        Money? change = sold?.ChangeDue ?? reserved?.ChangeDue;
        Card.Classes.Set("error", _error);
        MarkIcon.Kind = _error ? "note" : "check";
        Heading.Text = reserved is { } done
            ? L($"Réservation {done.Number} enregistrée. Solde dû : {Screen.Format.Money(done.BalanceDue)}.",
                $"Reservation {done.Number} saved. Balance due: {Screen.Format.Money(done.BalanceDue)}.")
            : L($"Facture {sold!.ReceiptNumber} encaissée.", $"Invoice {sold!.ReceiptNumber} paid.");
        State.Text = _message;
        State.IsVisible = !string.IsNullOrEmpty(_message);
        Change.IsVisible = change is { Cents: > 0 };
        ChangeAmount.Text = Screen.Format.Money(change);
        GiftButton.IsVisible = sold is not null;
        DuplicateButton.IsVisible = _printsReceipts && _duplicate;
        ReprintButton.IsEnabled = GiftButton.IsEnabled = DuplicateButton.IsEnabled = !_busy;
    }

    /// <summary>The sale was just paid: the print follows, and an adoption's contract comes out simulated.</summary>
    private async Task SoldAsync(Transaction sale)
    {
        _duplicate = false;
        Show(SaleWords.Printing(string.Empty, _printsReceipts, null, false, Lang).Trim(), error: false);
        Render();
        Task printing = FollowPrintingAsync(sale.TransactionId);
        await ShowContractAsync(sale);
        await printing;
    }

    /// <summary>
    /// Simulated adoption contract (demo): a page shown like the receipt, through the demo printer, only when the post shows
    /// its prints. No electronic signature, no extra screen after payment.
    /// </summary>
    private async Task ShowContractAsync(Transaction sale)
    {
        if (!Cart.ClaimContract(sale.TransactionId)) return;
        try
        {
            if (!(await Cart.PrintingAsync()).ShowsPreviews) return;
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
            return;
        }
        IReadOnlyList<AdoptionContractWindow.Adopted> adopted = AdoptionContractWindow.AdoptedIn(Cart.LastSoldCart, sale);
        if (adopted.Count == 0) return;
        string when = sale.FinalizedAt is { } at ? Screen.Format.DateTimeLabel(at) : string.Empty;
        new AdoptionContractWindow(sale, adopted, Lang, Screen.Format.Money, when).Show();
    }

    private async void OnReprint(object? sender, RoutedEventArgs e) => await EmitAsync(ReceiptFormat.Default, merchantCopy: false);

    /// <summary>Gift receipt: without the prices.</summary>
    private async void OnGift(object? sender, RoutedEventArgs e) => await EmitAsync(ReceiptFormat.Gift, merchantCopy: false);

    /// <summary>Merchant's duplicate (not to be handed to the customer).</summary>
    private async void OnDuplicate(object? sender, RoutedEventArgs e) => await EmitAsync(ReceiptFormat.Default, merchantCopy: true);

    /// <summary>The cross puts the receipt away: the next sale starts, as at the first item.</summary>
    private void OnClose(object? sender, RoutedEventArgs e) => Cart.StartNew();

    /// <summary>A double touch does not print twice.</summary>
    private async Task EmitAsync(ReceiptFormat format, bool merchantCopy)
    {
        if (_busy) return;
        if ((Cart.LastSale?.TransactionId ?? Cart.LastReservation?.TransactionId) is not { Length: > 0 } transactionId) return;
        _busy = true;
        Render();
        try
        {
            await _core.PrintAsync(transactionId, format, merchantCopy);
        }
        catch (RpcException ex)
        {
            Show(Screen.Explain(ex), error: true);
        }
        finally
        {
            _busy = false;
            Render();
        }
    }

    /// <summary>The sale hands back control before the printer: the notice follows what it really accepted.</summary>
    private async Task FollowPrintingAsync(string transactionId)
    {
        if (!_printsReceipts) return;
        PrintingSalePrints prints;
        try
        {
            prints = await SaleWords.PrintedAsync(Screen.Client, transactionId);
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
            return;
        }
        if (Cart.LastSale?.TransactionId != transactionId) return;
        (string printed, bool problem) = SaleWords.Printed(string.Empty, prints.State, false, Lang);
        _duplicate = prints.DuplicateAvailable;
        if (!_error) Show(printed.Trim(), error: problem);
        Render();
    }

    /// <summary>Reservation recorded: its receipt printed, its duplicate can be asked for.</summary>
    private async Task FollowReservationPrintsAsync(string transactionId)
    {
        if (!_printsReceipts || transactionId.Length == 0) return;
        try
        {
            PrintingSalePrints prints = await SaleWords.PrintedAsync(Screen.Client, transactionId);
            if (Cart.LastReservation?.TransactionId != transactionId) return;
            _duplicate = prints.DuplicateAvailable;
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
        }
    }

    private void Show(string? message, bool error)
    {
        _message = message;
        _error = error;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Cart.Changed -= OnCartChanged;
        base.Dispose(disposing);
    }
}
