using System.Globalization;
using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// What a pet store screen receives to talk to the engine: the post's <see cref="ContractScreen"/> (contract client, refusal
/// texts and formatting in its language, tracked session, events delivered on its thread), and what the example adds: store
/// name, post label, the post's link and startup, clock warning, local settings, expected badges and employee activity. One
/// per desktop post. No rule here: every read and every gesture is a contract
/// call.
/// </summary>
public sealed class PostScreen : IAsyncDisposable
{
    /// <summary>Store name until the server has told it, like the register.</summary>
    internal const string UnknownStoreName = "StillDeep";

    /// <summary>At most one activity every 5 seconds, as the contract asks (<c>SessionActivityRequest</c>).</summary>
    private const long ActivityEveryMilliseconds = 5_000;

    private readonly ContractScreen _contract;
    private readonly PostScreenOptions _options;
    private readonly IDisposable _registerFollow;
    private readonly IDisposable _registerReread;
    private readonly Lock _chatGate = new();
    private IDisposable? _chatStatus;
    private (string Shift, ShiftStatus Status) _chatShift = (string.Empty, ShiftStatus.Unspecified);
    private SessionState _opened = new();
    private SyncStatus _sync = new();
    private SessionClock _clock = new();
    private HostLocalSettings _local = new();
    private long _activityAt;

    private PostScreen(ContractScreen contract, PostScreenOptions options)
    {
        _contract = contract;
        _options = options;
        if (options.StoreName is { Length: > 0 } name) StoreName = name;
        // The post's link, startup and clock changed: read again before the screens, subscribed after.
        _registerFollow = contract.Events.Listen(FollowRegisterAsync,
            Event.PayloadOneofCase.RegisterLinkChanged, Event.PayloadOneofCase.RegisterStartupChanged, Event.PayloadOneofCase.RegisterClockChanged);
        _registerReread = contract.Events.OnResumed(RereadRegisterAsync);
    }

    /// <summary>One client per contract service (<c>Client.Session</c>, <c>Client.Shift</c>...), with this screen's headers.</summary>
    public IntelligenceClient Client => _contract.Client;

    /// <summary>Texts of the post's refusal codes, in the screen's language.</summary>
    public RefusalTexts Refusals => _contract.Refusals;

    /// <summary>Amounts, quantities and times in the screen's culture, in the post's time zone.</summary>
    public ScreenFormat Format => _contract.Format;

    /// <summary>The post's tracked session: <c>Session.Listen</c> on every change; the held shift goes with every call.</summary>
    public SessionFeed Session => _contract.Session;

    /// <summary>The post's events: <c>Events.Listen</c> and <c>Events.OnResumed</c>, to release with the screen.</summary>
    public EventFeed Events => _contract.Events;

    /// <summary>Post label given by the host: subtitle of the sign-in, store name while the company has none.</summary>
    public string PostLabel => _options.PostLabel;

    /// <summary>
    /// Language of this screen's labels (header <c>x-display-locale</c>), for the calls that take it as a field (<c>locale</c>);
    /// empty: the post's.
    /// </summary>
    public string DisplayLocale => _options.DisplayLocale ?? string.Empty;

    /// <summary>Store name (<c>ConfigService.GetPostConfig</c>), otherwise the post label; read again by <see cref="RefreshStoreNameAsync"/>.</summary>
    public string StoreName { get; private set; } = UnknownStoreName;

    /// <summary>Most recent session state: the tracked one, otherwise the one read at opening.</summary>
    public SessionState State => Session.Current ?? Volatile.Read(ref _opened);

    /// <summary>Link, barred post and startup (<c>SyncService.GetSyncStatus</c>), read again at every announced change.</summary>
    public SyncStatus Sync => Volatile.Read(ref _sync);

    /// <summary>The server answers: link online, uncertain or slow (like the register).</summary>
    public bool ServerConnected => Sync.Link is HostLinkState.Online or HostLinkState.Uncertain or HostLinkState.Slow;

    /// <summary>The post's clock (<c>SessionClockService.GetClock</c>): <c>Clock.Warning</c> is empty when the time is right.</summary>
    public SessionClock Clock => Volatile.Read(ref _clock);

    /// <summary>The post's local settings (<c>ConfigService.GetLocalSettings</c>): demo post and its password.</summary>
    public HostLocalSettings Local => Volatile.Read(ref _local);

    /// <summary>The signed-in employee holds this right (returned by the engine; to show or hide a gesture).</summary>
    public bool Can(string permission) => SessionRights.Grants(State, permission);

    /// <summary>Text of a refusal in the screen's language: the post's text for its code, otherwise the call's.</summary>
    public string Explain(RpcException exception) => _contract.Explain(exception);

    /// <summary>A screen read that fails with nothing to show (re-read, side list): goes to the host's report.</summary>
    public void Report(Exception exception) => Fault(exception);

    /// <summary>
    /// Opens the screen on the post's link: language and headers, refusal texts, the post's time zone, tracked session, event
    /// stream, then the post's local reads (session, link, clock, settings). A read that fails keeps its default value: the
    /// screen opens anyway. The store name, read from the server, waits for the sign-in screen
    /// (<see cref="RefreshStoreNameAsync"/>): an offline post does not delay its opening.
    /// </summary>
    public static async Task<PostScreen> OpenAsync(CallInvoker link, PostScreenOptions options, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(options);
        ContractScreen contract = await ContractScreen.OpenAsync(link, new ContractScreenOptions
        {
            Culture = options.Culture,
            DisplayLocale = options.DisplayLocale,
            Context = options.Context,
            Deliver = options.Deliver,
            Fault = options.Fault,
        }, ct).ConfigureAwait(false);
        PostScreen screen = new(contract, options);
        await screen.TryAsync(async () => Volatile.Write(ref screen._opened,
            await contract.Client.Session.GetSessionAsync(new SessionGetRequest(), cancellationToken: ct).ConfigureAwait(false))).ConfigureAwait(false);
        await screen.TryAsync(() => screen.RefreshSyncAsync(ct)).ConfigureAwait(false);
        await screen.TryAsync(() => screen.RefreshClockAsync(ct)).ConfigureAwait(false);
        await screen.TryAsync(async () => Volatile.Write(ref screen._local,
            await contract.Client.Config.GetLocalSettingsAsync(new HostGetLocalSettingsRequest(), cancellationToken: ct).ConfigureAwait(false))).ConfigureAwait(false);
        return screen;
    }

    /// <summary>Reads the store name again. Throws <see cref="RpcException"/> with neither server nor the post's copy: the name stays.</summary>
    public async Task<string> RefreshStoreNameAsync(CancellationToken ct = default)
    {
        PostConfig config = await Client.Config.GetPostConfigAsync(new GetPostConfigRequest(), cancellationToken: ct).ConfigureAwait(false);
        StoreName = _options.StoreName is { Length: > 0 } name ? name : StoreNameOf(config, _options.PostLabel);
        return StoreName;
    }

    /// <summary>The company name; empty, the post label (same fallback as the register).</summary>
    internal static string StoreNameOf(PostConfig config, string postLabel)
        => config.Store?.CompanyName is { Length: > 0 } name ? name : postLabel;

    /// <summary>Reads the post's link and startup again.</summary>
    public async Task<SyncStatus> RefreshSyncAsync(CancellationToken ct = default)
    {
        SyncStatus sync = await Client.Sync.GetSyncStatusAsync(new GetSyncStatusRequest(), cancellationToken: ct).ConfigureAwait(false);
        Volatile.Write(ref _sync, sync);
        return sync;
    }

    /// <summary>
    /// Retry button of the screen waiting for the server (damaged local database): wakes the delivery up and waits a little;
    /// the returned startup tells whether the register can open (<c>Startup.NeedsServer</c> false).
    /// </summary>
    public async Task<SyncStatus> RetryStartupAsync(CancellationToken ct = default)
    {
        SyncStatus sync = await Client.Sync.RetryStartupAsync(new HostRetryStartupRequest(), cancellationToken: ct).ConfigureAwait(false);
        Volatile.Write(ref _sync, sync);
        return sync;
    }

    private async Task RefreshClockAsync(CancellationToken ct = default)
        => Volatile.Write(ref _clock, await Client.SessionClock.GetClockAsync(new SessionClockRequest(), cancellationToken: ct).ConfigureAwait(false));

    /// <summary>
    /// The employee acts on screen (key, click): the shift's idle delay starts over. At most one activity every 5 seconds goes
    /// to the post; a contract call already counts as activity.
    /// </summary>
    public void NoteActivity()
    {
        long now = Environment.TickCount64;
        long last = Interlocked.Read(ref _activityAt);
        if (last != 0 && now - last < ActivityEveryMilliseconds) return;
        if (Interlocked.CompareExchange(ref _activityAt, now, last) != last) return;
        _ = ReportActivityAsync();
    }

    private async Task ReportActivityAsync()
    {
        try
        {
            await Client.Session.ReportActivityAsync(new SessionActivityRequest()).ConfigureAwait(false);
        }
        catch (RpcException ex)
        {
            Fault(ex);
        }
    }

    /// <summary>
    /// Waits for an employee's sealed badge (<c>ScanService.Expect</c>, SHIFT profile) while the screen is shown: a badge read
    /// while this wait is the current one goes to <paramref name="read"/> (<c>ScanResult.Employee</c>; <c>Code</c>, the whole
    /// badge, is sent back as is in <c>AUTH_MODE_BARCODE</c>); a refused read (<c>ScanFeed.refused</c>: unsealed badge, invalid
    /// seal, quantity <c>0*</c> typed, unsealed badge of a session without a shift) or a badge the post does not recognize
    /// (<c>found</c> false: unknown badge, silent server) goes to <paramref name="refused"/> with the post's text in the
    /// screen's language. Delivered on the screen's thread; to release with it.
    /// </summary>
    public IDisposable ExpectBadges(Func<ScanResult, Task> read, Func<string, Task> refused)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(refused);
        return new BadgeWait(this, read, refused);
    }

    /// <summary>
    /// Waits for the reads of a sale screen (<c>ScanService.Expect</c>, SALE profile) while the wait lives: the post puts an
    /// item into cart <paramref name="cartId"/> (empty: it opens one at the first item and keeps it). The input state (current
    /// wait, announced quantity) and every read go to <paramref name="received"/>, one at a time, on the screen's thread.
    /// To release with the screen, or when the sale changes cart.
    /// </summary>
    public IDisposable ExpectSale(string cartId, Func<ScanFeed, Task> received)
    {
        ArgumentNullException.ThrowIfNull(received);
        return new ScanWait(this, new ScanExpectRequest { Mode = ScanExpectMode.Resolve, Preset = ScanProfilePreset.Sale, CartId = cartId ?? string.Empty }, received);
    }

    /// <summary>
    /// Waits for the reads of a customers screen (<c>ScanService.Expect</c>, CUSTOMERS profile) while the wait lives: card,
    /// receipt, customer number... the read tells which customer it names (<c>ScanResult.member_id</c>). Every element of the
    /// stream goes to <paramref name="received"/>, one at a time, on the screen's thread. To release with the screen.
    /// </summary>
    public IDisposable ExpectCustomers(Func<ScanFeed, Task> received)
    {
        ArgumentNullException.ThrowIfNull(received);
        return new ScanWait(this, new ScanExpectRequest { Mode = ScanExpectMode.Resolve, Preset = ScanProfilePreset.Customers }, received);
    }

    /// <summary>
    /// Waits for the reads of an invoices or rentals screen (<c>ScanService.Expect</c>, RECEIPTS profile) while the wait
    /// lives: receipt, refund, ticket... the read tells which sale it names (<c>ScanResult.receipt</c>, <c>transaction_id</c>).
    /// Every element of the stream goes to <paramref name="received"/>, one at a time, on the screen's thread. To release
    /// with the screen.
    /// </summary>
    public IDisposable ExpectReceipts(Func<ScanFeed, Task> received)
    {
        ArgumentNullException.ThrowIfNull(received);
        return new ScanWait(this, new ScanExpectRequest { Mode = ScanExpectMode.Resolve, Preset = ScanProfilePreset.Receipts }, received);
    }

    /// <summary>
    /// Waits for the reads of a window that picks a product to attach to a message (<c>ScanService.Expect</c>, RAW mode) while
    /// the wait lives: the code arrives as it was read (<c>ScanFeed.raw</c>), nothing is resolved or put into the cart. Every
    /// element of the stream goes to <paramref name="received"/>, one at a time, on the screen's thread. To release with the window.
    /// </summary>
    public IDisposable ExpectRaw(Func<ScanFeed, Task> received)
    {
        ArgumentNullException.ThrowIfNull(received);
        return new ScanWait(this, new ScanExpectRequest { Mode = ScanExpectMode.Raw }, received);
    }

    /// <summary>
    /// Shows every print of the post's demo printer, whole, on the screen's thread (<c>PrintingService.WatchPrintPreviews</c>);
    /// released with the screen at the latest. Only on a post whose <c>GetPrintSettings</c> says <c>shows_previews</c>.
    /// </summary>
    public PrintPreviewFeed WatchPrintPreviews(Func<PrintPreview, Task> show) => _contract.WatchPrintPreviews(show);

    /// <summary>
    /// Chat of the shift's employee (<see cref="ContractScreen.Chat"/>), opened at first use: chat state, its events on the
    /// screen's thread, stream reconnected when the shift changes and language following the screen's. Pausing and resuming the
    /// shift (same shift) also read its state again. Released with the screen.
    /// </summary>
    public ChatFeed Chat
    {
        get
        {
            ChatFeed chat = _contract.Chat;
            lock (_chatGate)
            {
                if (_chatStatus is null)
                {
                    _chatShift = ShiftOf(State);
                    _chatStatus = Session.Listen(state => FollowChatStatusAsync(chat, state));
                }
            }
            return chat;
        }
    }

    /// <summary>Reads the chat state again after a screen gesture (question asked, answer stopped); a failure keeps the state and goes to the host's report.</summary>
    public async Task RefreshChatAsync()
    {
        try
        {
            await Chat.RefreshAsync().ConfigureAwait(true);
        }
        catch (RpcException ex)
        {
            Fault(ex);
        }
    }

    private async Task FollowChatStatusAsync(ChatFeed chat, SessionState state)
    {
        (string Shift, ShiftStatus Status) now = ShiftOf(state);
        (string Shift, ShiftStatus Status) known;
        lock (_chatGate)
        {
            known = _chatShift;
            _chatShift = now;
        }
        if (!RereadsChat(known, now)) return;
        try
        {
            await chat.RefreshAsync().ConfigureAwait(true);
        }
        catch (RpcException ex)
        {
            Fault(ex);
        }
    }

    /// <summary>Another shift already reconnects the chat stream (library); the same shift paused or resumed: only the state is read again.</summary>
    internal static bool RereadsChat((string Shift, ShiftStatus Status) known, (string Shift, ShiftStatus Status) now)
        => now.Shift.Length > 0 && string.Equals(known.Shift, now.Shift, StringComparison.Ordinal) && known.Status != now.Status;

    private static (string Shift, ShiftStatus Status) ShiftOf(SessionState state)
        => (state.Shift?.ShiftId ?? string.Empty, state.Shift?.Status ?? ShiftStatus.Unspecified);

    /// <summary>Sale named by an expected read (receipt, refund, ticket, sealed or not); null for any other read.</summary>
    public static Guid? SaleOf(ScanFeed item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.ItemCase == ScanFeed.ItemOneofCase.Read && item.Read.Receipt is { } receipt
            && ContractIds.TryGuid(receipt.TransactionId, out Guid sale) ? sale : null;
    }

    /// <summary>Runs <paramref name="work"/> on the screen's thread; an error goes to the host's report, delivery goes on.</summary>
    internal Task DeliverAsync(Func<Task> work) => OnScreenAsync(async () =>
    {
        try
        {
            await work().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fault(ex);
        }
    });

    /// <summary>Runs <paramref name="work"/> on the screen's thread (Blazor: <c>Deliver</c>; Avalonia desktop: <c>Context</c>) and waits for its end.</summary>
    private Task OnScreenAsync(Func<Task> work)
    {
        if (_options.Deliver is { } deliver) return deliver(work);
        if (_options.Context is not { } context) return work();
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Post(_ => work().ContinueWith(static (task, state) => Settle((TaskCompletionSource)state!, task), done, TaskScheduler.Default), null);
        return done.Task;
    }

    private static void Settle(TaskCompletionSource done, Task task)
    {
        if (task.Exception is { } failed) done.TrySetException(failed.InnerExceptions);
        else done.TrySetResult();
    }

    private void Fault(Exception exception) => _options.Fault?.Invoke(exception);

    private async Task FollowRegisterAsync(Event received)
    {
        if (received.PayloadCase == Event.PayloadOneofCase.RegisterClockChanged)
        {
            await TryAsync(() => RefreshClockAsync()).ConfigureAwait(true);
            return;
        }
        await TryAsync(() => RefreshSyncAsync()).ConfigureAwait(true);
    }

    private async Task RereadRegisterAsync()
    {
        await TryAsync(() => RefreshSyncAsync()).ConfigureAwait(true);
        await TryAsync(() => RefreshClockAsync()).ConfigureAwait(true);
    }

    private async Task TryAsync(Func<Task> read)
    {
        try
        {
            await read().ConfigureAwait(true);
        }
        catch (RpcException ex)
        {
            Fault(ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _registerFollow.Dispose();
        _registerReread.Dispose();
        lock (_chatGate)
        {
            _chatStatus?.Dispose();
            _chatStatus = null;
        }
        await _contract.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// A screen's badge wait: the <c>ScanService.Expect</c> stream, which returns the accepted badge, the refused read and the
    /// unknown badge, each with the post's text in the call's language. The post's notice stays raised for the other screens.
    /// </summary>
    private sealed class BadgeWait : IDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly PostScreen _screen;
        private readonly Func<ScanResult, Task> _read;
        private readonly Func<string, Task> _refused;
        private int _disposed;

        public BadgeWait(PostScreen screen, Func<ScanResult, Task> read, Func<string, Task> refused)
        {
            _screen = screen;
            _read = read;
            _refused = refused;
            CancellationToken ct = _stop.Token;
            _ = Task.Run(() => RunAsync(ct));
        }

        private async Task RunAsync(CancellationToken ct)
        {
            try
            {
                using AsyncServerStreamingCall<ScanFeed> call = _screen.Client.Scan.Expect(
                    new ScanExpectRequest { Mode = ScanExpectMode.Resolve, Preset = ScanProfilePreset.Shift }, cancellationToken: ct);
                while (await call.ResponseStream.MoveNext(ct).ConfigureAwait(false))
                {
                    ScanFeed item = call.ResponseStream.Current;
                    if (item.Read is { Employee: not null } badge)
                    {
                        await _screen.OnScreenAsync(() => GuardAsync(() => _read(badge))).ConfigureAwait(false);
                    }
                    else if (RefusedText(item) is { Length: > 0 } text)
                    {
                        await _screen.OnScreenAsync(() => GuardAsync(() => _refused(text))).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // Screen closed.
            }
            catch (RpcException) when (ct.IsCancellationRequested)
            {
                // Screen closed.
            }
            catch (RpcException ex)
            {
                // A link that does not wait for reads: the screen keeps its password.
                _screen.Fault(ex);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The screen's thread is closed (Blazor circuit ended): the wait stops with it.
                _screen.Fault(ex);
            }
        }

        /// <summary>
        /// Text to show for a refused read (<c>ScanRefused.message</c>, otherwise the post's text for the code) or a badge the post
        /// does not recognize (<c>ScanResult.message</c>); empty for any other element of the stream.
        /// </summary>
        private string RefusedText(ScanFeed item) => item.ItemCase switch
        {
            ScanFeed.ItemOneofCase.Refused => item.Refused.Message is { Length: > 0 } message
                ? message
                : _screen.Refusals.Of(item.Refused.RefusalCode) ?? string.Empty,
            ScanFeed.ItemOneofCase.Read when !item.Read.Found => item.Read.Message,
            _ => string.Empty,
        };

        private async Task GuardAsync(Func<Task> work)
        {
            if (Volatile.Read(ref _disposed) != 0) return;
            try
            {
                await work().ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _screen.Fault(ex);
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _stop.Cancel();
            _stop.Dispose();
        }
    }
}

/// <summary>
/// A screen's read wait (a sale on a cart, customers): the <c>ScanService.Expect</c> stream of its profile, delivered on the
/// screen's thread.
/// </summary>
internal sealed class ScanWait : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private int _disposed;

    public ScanWait(PostScreen screen, ScanExpectRequest expected, Func<ScanFeed, Task> received)
    {
        CancellationToken ct = _stop.Token;
        _ = Task.Run(() => RunAsync(screen, expected, received, ct));
    }

    private static async Task RunAsync(PostScreen screen, ScanExpectRequest expected, Func<ScanFeed, Task> received, CancellationToken ct)
    {
        try
        {
            using AsyncServerStreamingCall<ScanFeed> call = screen.Client.Scan.Expect(expected, cancellationToken: ct);
            while (await call.ResponseStream.MoveNext(ct).ConfigureAwait(false))
            {
                ScanFeed item = call.ResponseStream.Current;
                await screen.DeliverAsync(() => received(item)).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Screen left or cart changed: the next wait takes over.
        }
        catch (RpcException) when (ct.IsCancellationRequested)
        {
            // Screen left or cart changed: the next wait takes over.
        }
        catch (RpcException ex)
        {
            // A link that does not wait for reads: typing by hand remains.
            screen.Report(ex);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The screen's thread is closed: the wait stops with it.
            screen.Report(ex);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop.Cancel();
        _stop.Dispose();
    }
}

/// <summary>Settings of a <see cref="PostScreen"/>, given by the host that started the post.</summary>
public sealed record PostScreenOptions
{
    /// <summary>Post label, the store name while the company has none.</summary>
    public required string PostLabel { get; init; }

    /// <summary>The store's name chosen by the post, in place of the server's; null: the server's.</summary>
    public string? StoreName { get; init; }

    /// <summary>The screen's culture: formatting and language of the refusal texts.</summary>
    public CultureInfo Culture { get; init; } = CultureInfo.GetCultureInfo("fr-CA");

    /// <summary>Language of the labels the engine returns for this screen (header <c>x-display-locale</c>); null = the post's.</summary>
    public string? DisplayLocale { get; init; }

    /// <summary>The screen's thread (Avalonia desktop: <c>SynchronizationContext.Current</c>). Exclusive with <see cref="Deliver"/>.</summary>
    public SynchronizationContext? Context { get; init; }

    /// <summary>Delivery on the screen's thread (Blazor: <c>work =&gt; InvokeAsync(work)</c>). Exclusive with <see cref="Context"/>.</summary>
    public Func<Func<Task>, Task>? Deliver { get; init; }

    /// <summary>A read that fails, a screen error during a delivery, a stream not served.</summary>
    public Action<Exception>? Fault { get; init; }
}
