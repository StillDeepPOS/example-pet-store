using Avalonia.Controls;
using StillDeep.Examples.PetStore.Screen;
using ContractEvent = StillDeep.Intelligence.Contracts.V1.Event;
using SessionState = StillDeep.Intelligence.Contracts.V1.SessionState;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// A post screen (tab, sign-in, pause): the post's contract, and its subscriptions to the contract's session and events,
/// released with the screen. Events already arrive on the UI thread (<see cref="PetStoreApp"/>): a handler changes the
/// controls directly.
/// </summary>
public abstract class PosView : UserControl, IDisposable
{
    private readonly List<IDisposable> _subscriptions = [];

    protected PosView(PosContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Context = context;
    }

    protected PosContext Context { get; }

    /// <summary>The post's contract: <c>Screen.Client</c>, <c>Screen.Explain</c>, <c>Screen.Format</c>, <c>Screen.State</c>.</summary>
    protected PostScreen Screen => Context.Screen;

    /// <summary>The post's sale on the contract: cart, paid sale, reservation.</summary>
    protected SaleCart Cart => Context.Cart;

    protected Lang Lang => Context.Lang;

    protected MainShell? Shell => Context.Shell;

    /// <summary>The text in the post's language.</summary>
    protected string L(string french, string english) => Lang.L(french, english);

    /// <summary>Follows the contract's session (sign-in, shift, pause); the current state is <c>Screen.State</c>.</summary>
    protected void ListenSession(Func<SessionState, Task> handler) => _subscriptions.Add(Screen.Session.Listen(handler));

    /// <summary>Listens to the contract's events (<paramref name="cases"/>).</summary>
    protected void ListenContract(Func<ContractEvent, Task> handler, params ContractEvent.PayloadOneofCase[] cases)
        => _subscriptions.Add(Screen.Events.Listen(handler, cases));

    /// <summary>Subscription or read wait (<c>Screen.ExpectSale</c>, <c>Screen.ExpectBadges</c>...) released with the screen.</summary>
    protected T Keep<T>(T subscription) where T : IDisposable
    {
        _subscriptions.Add(subscription);
        return subscription;
    }

    /// <summary>The screen's notice: the sale's banner when it is shown, otherwise the window's toast.</summary>
    protected void Notice(string message, bool warning = true) => Shell?.Notify(message, warning);

    /// <summary>The tab shows (the first time included): it sets its read wait and re-reads what it shows.</summary>
    public virtual Task ShownAsync() => Task.CompletedTask;

    /// <summary>The tab hides: another tab, pause, sign-out.</summary>
    public virtual void Hidden()
    {
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!disposing) return;
        foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
        _subscriptions.Clear();
    }
}
