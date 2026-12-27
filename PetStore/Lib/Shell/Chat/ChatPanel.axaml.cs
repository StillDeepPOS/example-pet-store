using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Google.Protobuf;
using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using ContractChatState = StillDeep.Intelligence.Contracts.V1.ChatState;

namespace StillDeep.Examples.PetStore.Shell.Chat;

/// <summary>Colleague or assistant in the list, with their unread messages.</summary>
public sealed record ContactRow(ChatPeer Peer, string Name, string Initials, string Status, int Count)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Name;

    public bool HasUnread => Count > 0;

    public string Unread => Count > 9 ? "9+" : Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Product attached or cited: image, name and catalogue price; « Ajouter » adds it to the post's sale.</summary>
public sealed record ProductRow(Product Product, string Name, string Price, string? ImageUrl, bool CanAdd, string AddLabel)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Name;
}

/// <summary>Report shared in a message: a button with its title.</summary>
public sealed record ReportRow(ChatReport Report, string Title, string Tip)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Title;
}

/// <summary>A message bubble: on the right for the employee, on the left for the other.</summary>
public sealed record Bubble(string Text, bool Rich, bool Mine, string Time, IReadOnlyList<ProductRow> Products, bool Failure = false, bool Pending = false)
{
    public IReadOnlyList<ReportRow> Reports { get; init; } = [];

    public bool HasText => !string.IsNullOrWhiteSpace(Text);

    public bool HasTime => Time.Length > 0;
}

/// <summary>
/// The post's conversations: the list of reachable colleagues and of the assistant, then one conversation at a time.
/// Unread messages are counted here; messages, presence, assistant replies and refusals come from the post.
/// </summary>
public partial class ChatPanel : PosView
{
    private readonly Dictionary<long, int> _unread = [];
    private readonly List<Product> _pending = [];
    private readonly List<ChatAiFile> _files = [];
    private List<ChatMessage> _messages = [];
    private IReadOnlyList<ChatPeer> _roster = [];
    private ChatPeer? _peer;

    /// <summary>
    /// Changes at every conversation left (another contact, back to the list, register locked): a send that ends afterwards
    /// only touches the conversation it left from.
    /// </summary>
    private int _conversation;
    private IDisposable? _rawScan;
    private string? _error;
    private bool _sending;

    /// <summary>Every call this panel makes to the POS core (ChatPanel.Core.cs).</summary>
    private readonly ChatCore _core;

    public ChatPanel(PosContext context) : base(context)
    {
        _core = new ChatCore(context.Screen);
        InitializeComponent();
        StopButton.Content = L("Arrêter", "Stop");
        NewTopicButton.Content = L("Nouvelle conversation", "New conversation");
        ToolTip.SetTip(NewTopicButton, L("L'assistant oublie cette conversation et repart de zéro", "The assistant forgets this conversation and starts over"));
        ToolTip.SetTip(BackButton, L("Toutes les conversations", "All conversations"));
        ToolTip.SetTip(CloseButton, L("Fermer", "Close"));
        ProductButton.Content = L("Produit", "Product");
        ToolTip.SetTip(ProductButton, L("Scanner ou chercher un produit à joindre au message", "Scan or search for a product to attach to the message"));
        FileButton.Content = L("Fichier", "File");
        ToolTip.SetTip(FileButton, L("Joindre une photo, un PDF, un classeur Excel, un CSV ou un texte à la question", "Attach a photo, a PDF, an Excel workbook, a CSV or a text file to the question"));
        ProductQuery.PlaceholderText = L("Code ou nom du produit, puis Entrée", "Product code or name, then Enter");
        Input.PlaceholderText = L("Message", "Message");
        SendButton.Content = L("Envoyer", "Send");
        NoContact.Text = L("Personne d'autre n'est en ligne.", "Nobody else is online.");
        Keep(Screen.Chat.Listen(OnChatAsync));
        Keep(Screen.Chat.OnChanged(_ =>
        {
            Render();
            return Task.CompletedTask;
        }));
        Render();
    }

    /// <summary>Unread, presence or opening changed: the window's Conversations button is redrawn.</summary>
    public event Action? Changed;

    public bool IsOpen { get; private set; }

    /// <summary>Chat online and employee signed in: the Conversations button shows.</summary>
    public bool Available => PostChat.IsOnline(Screen.Chat.Current) && SessionRights.SignedIn(Screen.State);

    /// <summary>Register held by the employee (shift open): during a pause, nobody speaks for the absent employee.</summary>
    private bool Usable => Available && Screen.State.Shift?.Status == ShiftStatus.Open;

    public int UnreadTotal => _unread.Values.Sum();

    private bool Online => PostChat.IsOnline(Screen.Chat.Current);

    private bool Thinking => _peer is { IsAi: true } && Screen.Chat.Current.AiThinking;

    /// <summary>Conversations button: the panel opens on the list, or closes.</summary>
    public void Toggle()
    {
        IsOpen = !IsOpen && Usable;
        if (IsOpen) _ = LoadRosterAsync();
        Render();
    }

    /// <summary>Session, shift or connection changed.</summary>
    public void Refresh() => Render();

    // ---- Chat events -----------------------------------------------------------------------------------------------------

    private Task OnChatAsync(ChatEvent received)
    {
        switch (received.PayloadCase)
        {
            case ChatEvent.PayloadOneofCase.PresenceChanged:
                _ = LoadRosterAsync();
                break;
            case ChatEvent.PayloadOneofCase.ContactPresenceChanged:
                long contact = PostChat.UserIdOf(received.ContactPresenceChanged.UserId);
                bool online = received.ContactPresenceChanged.IsOnline;
                if (_roster.Any(c => c.UserId == contact))
                {
                    _roster = Sorted(_roster.Select(c => c.UserId == contact ? c with { IsOnline = online } : c));
                }
                else if (online && IsOpen)
                {
                    _ = LoadRosterAsync();
                }
                if (_peer?.UserId == contact) _peer = _peer with { IsOnline = online };
                break;
            case ChatEvent.PayloadOneofCase.MessageArrived:
                ChatMessage message = received.MessageArrived.Message;
                long sender = PostChat.UserIdOf(message.SenderUserId);
                if (IsShowing(sender)) _messages.Add(message);
                else _unread[sender] = _unread.GetValueOrDefault(sender) + 1;
                if (_roster.All(c => c.UserId != sender)) _ = LoadRosterAsync();
                break;
            case ChatEvent.PayloadOneofCase.MessageChanged:
                int index = _messages.FindIndex(m => m.MessageId == received.MessageChanged.Message.MessageId);
                if (index >= 0 && received.MessageChanged.Deleted) _messages.RemoveAt(index);
                else if (index >= 0) _messages[index] = PostChat.Edited(_messages[index], received.MessageChanged.Message);
                break;
            case ChatEvent.PayloadOneofCase.AiReplied:
                ChatAiReply reply = received.AiReplied.Reply;
                if (_peer is { IsAi: true } && IsOpen)
                {
                    _error = reply.Ok ? null : L("L'assistant n'a pas pu répondre : ", "The assistant could not answer: ")
                        + (reply.ErrorMessage.Length > 0 ? reply.ErrorMessage : reply.ErrorCode);
                }
                else if (_roster.FirstOrDefault(c => c.IsAi) is { } assistant)
                {
                    _unread[assistant.UserId] = _unread.GetValueOrDefault(assistant.UserId) + 1;
                }
                break;
        }
        Render();
        return Task.CompletedTask;
    }

    private bool IsShowing(long userId) => IsOpen && _peer?.UserId == userId;

    private IReadOnlyList<ChatPeer> Sorted(IEnumerable<ChatPeer> peers)
        => [.. peers.OrderByDescending(c => c.IsAi).ThenByDescending(c => c.IsOnline).ThenBy(c => c.DisplayName, StringComparer.Create(Lang.Culture, true))];

    private async Task LoadRosterAsync()
    {
        try
        {
            _roster = Online
                ? Sorted((await _core.ColleaguesAsync()).Select(ChatPeer.From))
                : [];
        }
        catch (RpcException)
        {
            _roster = [];
        }
        Render();
    }

    // ---- Display ---------------------------------------------------------------------------------------------------------

    private string StatusOf(ChatPeer peer)
        => peer.IsAi ? L("Assistant IA", "AI assistant") : peer.IsOnline ? L("En ligne", "Online") : L("Hors ligne", "Offline");

    /// <summary>The whole panel, according to the chat's state: list or conversation, input, unread.</summary>
    private void Render()
    {
        if (!Available) _unread.Clear();
        if (!Usable)
        {
            // Register locked (pause, shift closed, offline): the panel closes, unread messages wait for the resume.
            IsOpen = false;
            if (_peer is not null) _conversation++;
            _peer = null;
            // Pause, end of shift or sign-out: the draft and its files do not pass to the next employee.
            Input.Text = string.Empty;
            _pending.Clear();
            _files.Clear();
        }
        if (!IsOpen || _peer is null) ShowProductSearch(false);
        IsVisible = IsOpen;
        bool talking = _peer is not null;
        BackButton.IsVisible = talking;
        PeerAvatar.IsVisible = talking;
        StopButton.IsVisible = Thinking;
        NewTopicButton.IsVisible = _peer is { IsAi: true } && !Thinking && Screen.Chat.Current.AiConversation.Count > 0;
        Contacts.IsVisible = !talking;
        Conversation.IsVisible = talking;
        Compose.IsVisible = talking;
        if (_peer is { } peer)
        {
            PeerInitials.Text = peer.Initials;
            TitleText.Text = peer.DisplayName;
            StatusText.Text = StatusOf(peer);
            RenderConversation(peer);
        }
        else
        {
            TitleText.Text = L("Conversations", "Conversations");
            StatusText.Text = L("Collègues en ligne et assistant", "Colleagues online and assistant");
            ContactRow[] rows = [.. _roster.Select(c => new ContactRow(c, c.DisplayName, c.Initials, StatusOf(c), _unread.GetValueOrDefault(c.UserId)))];
            Contacts.SelectionChanged -= OnContact;
            Contacts.ItemsSource = rows;
            Contacts.SelectedItem = null;
            Contacts.SelectionChanged += OnContact;
            NoContact.IsVisible = rows.Length == 0;
        }
        Changed?.Invoke();
    }

    private void RenderConversation(ChatPeer peer)
    {
        NoContact.IsVisible = false;
        ContractChatState state = Screen.Chat.Current;
        List<Bubble> bubbles = [];
        if (peer.IsAi)
        {
            Hint.Text = L("Posez une question : un produit, une procédure de caisse, un conseil pour un client.", "Ask a question: a product, a register procedure, advice for a customer.");
            Hint.IsVisible = state.AiConversation.Count == 0;
            foreach (ChatAiTurn turn in state.AiConversation)
            {
                bool mine = turn.Role == PostChat.UserRole;
                bubbles.Add(new Bubble(turn.Content, Rich: !mine, mine, string.Empty, Products(turn.Products)));
            }
            if (state.AiThinking) bubbles.Add(new Bubble(L("L'assistant réfléchit…", "The assistant is thinking…"), false, false, string.Empty, [], Pending: true));
        }
        else
        {
            long me = PostChat.Me(state);
            Hint.Text = L($"Aucun message avec {peer.DisplayName} pour l'instant.", $"No messages with {peer.DisplayName} yet.");
            Hint.IsVisible = _messages.Count == 0;
            foreach (ChatMessage message in _messages)
            {
                bubbles.Add(new Bubble(message.Body, false, PostChat.UserIdOf(message.SenderUserId) == me, Screen.Format.TimeLabel(message.CreatedAt), Products(message.Products)) { Reports = Reports(message.Reports) });
            }
        }
        if (_error is { } error) bubbles.Add(new Bubble(error, false, false, string.Empty, [], Failure: true));
        Messages.ItemsSource = bubbles;
        Dispatcher.UIThread.Post(Scroller.ScrollToEnd, DispatcherPriority.Background);

        AiStatus.IsVisible = peer.IsAi && state.AiStatus.Length > 0;
        AiStatusText.Text = state.AiStatus;
        // Only the assistant reads files: a colleague receives text and products.
        FileButton.IsVisible = peer.IsAi;
        ProductButton.IsEnabled = Online;
        FileButton.IsEnabled = Online;
        Input.IsEnabled = Online;
        SendButton.IsEnabled = Online && !Thinking && !_sending;
        RenderAttached();
    }

    /// <summary>Products cited: « Ajouter » only during a shift, for an active item.</summary>
    private List<ProductRow> Products(IEnumerable<Product> products) => [.. products.Select(p => Row(p, Screen.State.Shift is not null && p.IsActive))];

    private List<ReportRow> Reports(IEnumerable<ChatReport> reports)
        => [.. reports.Select(r => new ReportRow(r, r.Title.Length > 0 ? r.Title : L("Ouvrir le rapport", "Open the report"), L("Ouvrir ce rapport", "Open this report")))];

    /// <summary>A product as the catalogue shows it: its name and tile price, returned by the post.</summary>
    private ProductRow Row(Product p, bool canAdd)
    {
        ScreenFormat format = Screen.Format;
        return new ProductRow(p, ItemText.Name(p.DisplayName), format.TilePrice(p.TilePrice), p.ImageUrl, canAdd, L("Ajouter", "Add"));
    }

    /// <summary>What will go with the next message: one button per product or file, a click removes it.</summary>
    private void RenderAttached()
    {
        Attached.Children.Clear();
        foreach (Product product in _pending)
        {
            Button chip = new() { Content = ItemText.Name(product.DisplayName) + "  ×", Classes = { "action" } };
            ToolTip.SetTip(chip, L("Retirer", "Remove"));
            chip.Click += (_, _) =>
            {
                _pending.Remove(product);
                RenderAttached();
            };
            Attached.Children.Add(chip);
        }
        foreach (ChatAiFile file in _files)
        {
            Button chip = new() { Content = file.FileName + "  ×", Classes = { "action" } };
            ToolTip.SetTip(chip, L("Retirer ce fichier", "Remove this file"));
            chip.Click += (_, _) =>
            {
                _files.Remove(file);
                RenderAttached();
            };
            Attached.Children.Add(chip);
        }
        Attached.IsVisible = Attached.Children.Count > 0;
    }

    // ---- Gestures --------------------------------------------------------------------------------------------------------

    private async void OnContact(object? sender, SelectionChangedEventArgs e)
    {
        if (Contacts.SelectedItem is not ContactRow row) return;
        _conversation++;
        _peer = row.Peer;
        _unread.Remove(row.Peer.UserId);
        _messages = [];
        _error = null;
        _pending.Clear();
        _files.Clear();
        // A draft is never sent to a recipient other than the one it was typed for.
        Input.Text = string.Empty;
        Render();
        Input.Focus();
        if (row.Peer.IsAi) return;
        try
        {
            ChatGetConversationResponse read = await _core.ConversationAsync(row.Peer.UserId);
            if (_peer?.UserId != row.Peer.UserId) return;
            _messages = [.. read.Messages];
        }
        catch (RpcException ex)
        {
            _error = Screen.Explain(ex);
        }
        Render();
    }

    private void OnBack(object? sender, RoutedEventArgs e)
    {
        _conversation++;
        _peer = null;
        _ = LoadRosterAsync();
        Render();
    }

    private void OnClose(object? sender, RoutedEventArgs e)
    {
        IsOpen = false;
        Render();
    }

    /// <summary>Interrupts the assistant's reply.</summary>
    private async void OnStop(object? sender, RoutedEventArgs e)
    {
        try
        {
            await _core.StopAssistantAsync();
        }
        catch (RpcException ex)
        {
            _error = Screen.Explain(ex);
            Render();
        }
    }

    /// <summary>
    /// The assistant forgets the conversation (<c>EndAiConversation</c>): the next question starts from scratch, without the
    /// history or the earlier products.
    /// </summary>
    private async void OnNewTopic(object? sender, RoutedEventArgs e)
    {
        try
        {
            await _core.NewAssistantTopicAsync();
            _error = null;
        }
        catch (RpcException ex)
        {
            _error = Screen.Explain(ex);
        }
        Render();
    }

    /// <summary>Product cited in a message: it goes to the post's sale, a refusal comes back as a notice.</summary>
    private async void OnAddProduct(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not ProductRow row || Shell is not { } shell) return;
        string? refused = await shell.OfferToSaleAsync(row.Product.ProductId);
        if (refused is null) shell.NotifySuccess(L($"{row.Name} ajouté à la vente.", $"{row.Name} added to the sale."));
        else shell.Notify(refused, warning: true);
    }

    /// <summary>
    /// The server says where the report opens, then it opens in the browser of the post, with the rights of the employee who
    /// signs in there. Only a web address opens.
    /// </summary>
    private async void OnOpenReport(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not ReportRow row || TopLevel.GetTopLevel(this) is not { } top) return;
        try
        {
            string address = await _core.ReportAddressAsync(row.Report);
            bool opened = Uri.TryCreate(address, UriKind.Absolute, out Uri? page) && (page.Scheme == Uri.UriSchemeHttp || page.Scheme == Uri.UriSchemeHttps)
                && await top.Launcher.LaunchUriAsync(page);
            if (!opened) Shell?.Notify(L("Le navigateur ne s'est pas ouvert.", "The browser did not open."), warning: true);
        }
        catch (RpcException ex)
        {
            Shell?.Notify(Screen.Explain(ex), warning: true);
        }
    }

    private void OnProductButton(object? sender, RoutedEventArgs e)
    {
        ShowProductSearch(!ProductSearch.IsVisible);
        if (ProductSearch.IsVisible) ProductQuery.Focus();
    }

    /// <summary>
    /// Search for a product to attach. While it is open, the keyboard scanner belongs to it (<c>ExpectRaw</c>): a code read is
    /// searched like a typed code, instead of landing in the sale.
    /// </summary>
    private void ShowProductSearch(bool show)
    {
        if (ProductSearch.IsVisible == show) return;
        ProductSearch.IsVisible = show;
        ProductsFound.ItemsSource = null;
        ProductQuery.Text = string.Empty;
        _rawScan?.Dispose();
        _rawScan = show ? Screen.ExpectRaw(OnProductScannedAsync) : null;
    }

    private async Task OnProductScannedAsync(ScanFeed item)
    {
        if (item.Raw is not { } raw) return;
        ProductQuery.Text = raw.Code;
        await LookUpProductAsync();
    }

    private async void OnProductQueryKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await LookUpProductAsync();
    }

    /// <summary>A code found as is is attached right away; otherwise the list of items found is picked from.</summary>
    private async Task LookUpProductAsync()
    {
        try
        {
            ChatProductsFound found = await ChatProductSearch.FindAsync(Screen, ProductQuery.Text);
            if (found.Picked is { } picked)
            {
                Attach(picked);
                return;
            }
            ProductsFound.ItemsSource = found.Found.Select(p => Row(p, canAdd: false)).ToList();
        }
        catch (RpcException ex)
        {
            _error = Screen.Explain(ex);
            Render();
        }
    }

    private void OnProductFound(object? sender, SelectionChangedEventArgs e)
    {
        if (ProductsFound.SelectedItem is ProductRow row) Attach(row.Product);
    }

    private void Attach(Product product)
    {
        if (_pending.All(p => p.ProductId != product.ProductId)) _pending.Add(product);
        ShowProductSearch(false);
        RenderAttached();
        Input.Focus();
    }

    /// <summary>
    /// Files for the assistant. The post checks the type and the size again; the bounds read here (<c>ai_file_limits</c>,
    /// always given by the post) avoid a send bound to be refused and never let more than <c>max_bytes</c> be read into memory.
    /// </summary>
    private async void OnFileButton(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage || Screen.Chat.Current.AiFileLimits is not { } limits) return;
        IReadOnlyList<IStorageFile> chosen = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = true,
            Title = L("Joindre à la question", "Attach to the question"),
            FileTypeFilter = [new FilePickerFileType(L("Images, PDF, classeurs et textes", "Images, PDF, workbooks and text")) { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.gif", "*.webp", "*.pdf", "*.txt", "*.md", "*.csv", "*.xlsx"] }],
        });
        _error = null;
        foreach (IStorageFile file in chosen)
        {
            if (_files.Count >= limits.MaxFiles)
            {
                _error = L($"Au plus {limits.MaxFiles} fichiers par question.", $"At most {limits.MaxFiles} files per question.");
                break;
            }
            ByteString? content = await ReadBoundedAsync(file, limits.MaxBytes);
            if (content is null)
            {
                _error = L($"{file.Name} : vide ou de plus de {limits.MaxBytes / (1024 * 1024)} Mo.", $"{file.Name}: empty or larger than {limits.MaxBytes / (1024 * 1024)} MB.");
                continue;
            }
            _files.Add(new ChatAiFile { FileName = file.Name, Content = content });
        }
        Render();
        Input.Focus();
    }

    /// <summary>
    /// The file, or null if it is empty or exceeds <paramref name="maxBytes"/>. The announced size is checked before opening;
    /// the read still stops as soon as the bound is crossed, since a file may not announce its size.
    /// </summary>
    private static async Task<ByteString?> ReadBoundedAsync(IStorageFile file, long maxBytes)
    {
        if ((await file.GetBasicPropertiesAsync()).Size is ulong size && size > (ulong)maxBytes) return null;
        await using Stream stream = await file.OpenReadAsync();
        using MemoryStream read = new();
        byte[] buffer = new byte[81920];
        int count;
        while ((count = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, maxBytes + 1 - read.Length)))) > 0)
        {
            await read.WriteAsync(buffer.AsMemory(0, count));
            if (read.Length > maxBytes) return null;
        }
        return read.Length == 0 ? null : ByteString.CopyFrom(read.GetBuffer(), 0, (int)read.Length);
    }

    private void OnInputKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers.HasFlag(KeyModifiers.Shift)) return;
        e.Handled = true;
        _ = SendAsync();
    }

    private void OnSend(object? sender, RoutedEventArgs e) => _ = SendAsync();

    /// <summary>
    /// The field empties before sending: a second Enter during the round trip sends nothing more. A refused send gives back to
    /// the field what was typed, only if the same conversation is still open: a draft never passes to another recipient.
    /// Elsewhere, the refusal shows as a notice.
    /// </summary>
    private async Task SendAsync()
    {
        string text = (Input.Text ?? string.Empty).Trim();
        if (_peer is not { } peer || _sending || (text.Length == 0 && _pending.Count == 0 && _files.Count == 0)) return;
        _sending = true;
        _error = null;
        List<Product> products = [.. _pending];
        List<ChatAiFile> files = [.. _files];
        int conversation = _conversation;
        Input.Text = string.Empty;
        _pending.Clear();
        _files.Clear();
        Render();
        try
        {
            if (peer.IsAi)
            {
                await AskAiAsync(text, products, files);
            }
            else
            {
                ChatMessage sent = await _core.SendAsync(peer.UserId, text, products.Select(p => p.ProductId));
                if (conversation == _conversation) _messages.Add(sent);
            }
        }
        catch (RpcException ex) when (conversation != _conversation)
        {
            Screen.Report(ex);
        }
        catch (RpcException ex)
        {
            _error = Screen.Explain(ex);
            if (string.IsNullOrEmpty(Input.Text)) Input.Text = text;
            if (_pending.Count == 0) _pending.AddRange(products);
            if (_files.Count == 0) _files.AddRange(files);
        }
        finally
        {
            _sending = false;
        }
        Render();
        Input.Focus();
    }

    /// <summary>
    /// Question to the assistant with the post's sale (<c>cart_id</c>): its additions go to that cart, which the sale screen
    /// shows. The reply arrives through the chat tracking.
    /// </summary>
    private async Task AskAiAsync(string text, List<Product> products, List<ChatAiFile> files)
    {
        ChatAskAiRequest ask = new() { Question = text, CartId = await SaleShownAsync() };
        ask.ProductIds.AddRange(products.Select(p => p.ProductId));
        ask.Files.AddRange(files);
        ask.CustomerFields.AddRange(PostChat.WholeCustomerFile);
        await _core.AskAssistantAsync(ask);
    }

    /// <summary>The post's sale, opened if needed; with no sale possible, the question goes without it.</summary>
    private async Task<string> SaleShownAsync()
    {
        try
        {
            return await Cart.EnsureAsync() ?? string.Empty;
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
            return string.Empty;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _rawScan?.Dispose();
            _rawScan = null;
        }
        base.Dispose(disposing);
    }
}
