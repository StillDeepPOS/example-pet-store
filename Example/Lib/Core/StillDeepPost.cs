using System.Globalization;
using Grpc.Core;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Pos.Lib;

namespace SimplePetStore.Core;

/// <summary>
/// The point of sale of this computer, and the only door to it.
/// <para>
/// 1. <see cref="StartAsync"/> starts the register (StillDeep.Pos.Lib) inside this process, with the settings of
///    <c>pos.json</c> (post id, server address, receipt printer...).
/// 2. It then opens the public contract on the register's direct link (<see cref="ContractScreen"/>): a gRPC client per
///    service (<see cref="Client"/>), refusal texts in the screen language (<see cref="Explain"/>), money formatting
///    (<see cref="Format"/>), the session followed live (<see cref="Session"/>) and the register events.
/// 3. Each topic of the store is a small class built on that contract: <see cref="Employees"/>, <see cref="Shift"/>,
///    <see cref="Catalog"/>, <see cref="Sale"/>, <see cref="Customers"/>, <see cref="Adoption"/>, <see cref="Grooming"/>.
/// </para>
/// The engine decides everything (prices, taxes, totals, rights, what can be adopted...): this code only asks and
/// passes the answers on. Every call can throw <see cref="RpcException"/>; <see cref="Explain"/> turns it into the text to show.
/// </summary>
public sealed class StillDeepPost : IAsyncDisposable
{
    private readonly PosApplication _register;
    private readonly ContractScreen _contract;

    private StillDeepPost(PosApplication register, ContractScreen contract, HostLocalSettings local, bool showsPrintPreviews)
    {
        _register = register;
        _contract = contract;
        Local = local;
        ShowsPrintPreviews = showsPrintPreviews;
        Employees = new Employees(this);
        Shift = new ShiftDesk(this);
        Catalog = new Catalog(this);
        Sale = new Sale(this);
        Customers = new Customers(this);
        Adoption = new Adoption(this);
        Grooming = new Grooming(this);
    }

    /// <summary>
    /// One gRPC client per contract service: <c>Client.Sales</c>, <c>Client.Shift</c>, <c>Client.Catalog</c>... Internal on
    /// purpose: the windows never call the contract themselves, they go through the topic classes of this project.
    /// </summary>
    internal IntelligenceClient Client => _contract.Client;

    /// <summary>Money, quantities and times in the screen culture, in the time zone of the post.</summary>
    public ScreenFormat Format => _contract.Format;

    /// <summary>Latest session state pushed by the register: employee signed in, open shift, rights.</summary>
    public SessionState Session => _contract.Session.Current ?? new SessionState();

    /// <summary>Label of the post from <c>pos.json</c> (for example « Caisse boutique »).</summary>
    public string PostLabel => _register.Settings.PostLabel;

    /// <summary>Local settings of the post: demo mode and its password, installed extensions.</summary>
    public HostLocalSettings Local { get; }

    /// <summary>
    /// The post has no real printer: each print comes back as page images (<see cref="WatchPrintPreviews"/>) for the
    /// screen to show. With a real printer the register prints by itself.
    /// </summary>
    public bool ShowsPrintPreviews { get; }

    public Employees Employees { get; }

    public ShiftDesk Shift { get; }

    public Catalog Catalog { get; }

    public Sale Sale { get; }

    public Customers Customers { get; }

    public Adoption Adoption { get; }

    public Grooming Grooming { get; }

    /// <summary>
    /// Starts the register of this computer and opens the contract on it. Call it from the UI thread: session changes and
    /// events are then delivered on that thread, so handlers can update controls directly. <paramref name="startup"/> follows
    /// each step of the start (connection, extension downloads, sales sent).
    /// </summary>
    public static async Task<StillDeepPost> StartAsync(CultureInfo culture, IProgress<PosStartupSync>? startup = null)
    {
        ArgumentNullException.ThrowIfNull(culture);

        // pos.json next to the executable: post id, server address (Server.Service), label, printer...
        PosSettings settings = PosApplication.LoadSettings();
        // Screens go through the contract only (this example never calls Pos.Lib directly after the start).
        settings.ScreensOnContract = true;
        PosApplication register = await PosApplication.StartAsync(settings, new StillDeep.Pos.Devices.Windows.WindowsPosDevices(), startup);

        ContractScreen contract = await ContractScreen.OpenAsync((await register.Host.StartContractAsync()).Invoker, new ContractScreenOptions
        {
            Culture = culture,
            DisplayLocale = culture.Name,
            // Session and events delivered on the UI thread (WinForms synchronization context).
            Context = SynchronizationContext.Current,
            Fault = ex => System.Diagnostics.Trace.TraceWarning("Contract: {0}", ex.Message),
        });

        // Product names, categories and payment methods in the screen language.
        await contract.Client.Session.SetScreenLanguageAsync(new SessionLanguageRequest { Language = culture.Name });
        HostLocalSettings local = await contract.Client.Config.GetLocalSettingsAsync(new HostGetLocalSettingsRequest());
        PrintingSettings printing = await contract.Client.Printing.GetPrintSettingsAsync(new PrintingSettingsRequest());
        return new StillDeepPost(register, contract, local, printing.ShowsPreviews);
    }

    /// <summary>
    /// The extension this store needs but the post did not load (<c>pets</c> or <c>cash_rounding</c>), or null when both are
    /// there. Without them the engine would refuse adoptions or pay cash to the cent.
    /// </summary>
    public string? MissingExtension()
    {
        foreach (string code in new[] { "pets", "cash_rounding" })
        {
            if (!Local.Extensions.Any(e => e.Code == code)) return code;
        }
        return null;
    }

    /// <summary>Calls <paramref name="changed"/> each time the session changes (sign in, sign out, shift opened or closed).</summary>
    public IDisposable OnSessionChanged(Action<SessionState> changed)
        => _contract.Session.Listen(state =>
        {
            changed(state);
            return Task.CompletedTask;
        });

    /// <summary>Calls <paramref name="received"/> for each register event of the given kinds.</summary>
    public IDisposable OnEvents(Func<Event, Task> received, params Event.PayloadOneofCase[] kinds) => _contract.Events.Listen(received, kinds);

    /// <summary>Each print of a post without printer, as page images (see <see cref="ShowsPrintPreviews"/>).</summary>
    public IAsyncDisposable WatchPrintPreviews(Func<PrintPreview, Task> show) => _contract.WatchPrintPreviews(show);

    /// <summary>The text of a refusal, in the screen language: what to show to the employee.</summary>
    public string Explain(RpcException exception) => _contract.Explain(exception);

    /// <summary>Why <see cref="StartAsync"/> failed, for the employee: the register's own text, never a raw gRPC status.</summary>
    public static string ExplainStart(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception is RpcException { Status.Detail: { Length: > 0 } detail } ? detail : PosFormat.Explain(exception);
    }

    /// <summary>The employee touched the screen: the idle timer of the shift starts again (at most one call per 5 seconds).</summary>
    public void NoteActivity()
    {
        long now = Environment.TickCount64;
        if (now - _activityAt < 5_000) return;
        _activityAt = now;
        _ = ReportActivityAsync();
    }

    private long _activityAt = -5_000;

    private async Task ReportActivityAsync()
    {
        try
        {
            await Client.Session.ReportActivityAsync(new SessionActivityRequest());
        }
        catch (RpcException)
        {
            // Activity is a hint: the next call counts as activity anyway.
        }
    }

    /// <summary>Stops in order: the sale follow-up, the contract, then the register.</summary>
    public async ValueTask DisposeAsync()
    {
        Sale.Dispose();
        await _contract.DisposeAsync();
        await _register.DisposeAsync();
    }
}
