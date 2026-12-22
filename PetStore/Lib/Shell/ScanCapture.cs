using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using StillDeep.Pos.Lib;
using StillDeep.Pos.Lib.Events;
using StillDeep.Pos.Lib.Input;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>Window that waits for keyboard scanner reads (post window, choosing a customer or an item).</summary>
internal interface IScanWindow;

/// <summary>
/// Scanner that presents itself as a keyboard, captured for every window of the post: whatever field has the focus, the
/// keystrokes also go through the lib (<see cref="PosApplication.Input"/>), which recognises a reader's cadence. They reach
/// the field like any keystroke: human typing, even fast, is never held back. On the Enter of a recognised read, the field
/// returns to its previous state and Enter does not validate it. A window that does not wait for a read (amount, quantity,
/// note) drops it: a barcode never becomes an amount. A serial reader does not go through the keyboard: while no active
/// window waits for a read, the lib refuses them all (<see cref="PosInput.Suspend"/>). A host device, installed at startup
/// by <see cref="PetStoreApp"/>.
/// </summary>
internal static class ScanCapture
{
    private static PosApplication? s_app;
    private static IDisposable? s_suspended;

    /// <summary>Active field just before the first keystroke of the read in progress.</summary>
    private static Typed? s_before;

    /// <summary>Once per process; readers can change along the way, each keystroke reads the configuration again.</summary>
    public static void Install(PosApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        bool first = s_app is null;
        s_app = app;
        if (!first) return;
        InputElement.TextInputEvent.AddClassHandler<Window>(OnTextInput, RoutingStrategies.Tunnel);
        InputElement.KeyDownEvent.AddClassHandler<Window>(OnKeyDown, RoutingStrategies.Tunnel);
        WindowBase.IsActiveProperty.Changed.AddClassHandler<Window>((_, _) => FollowActiveWindow());
    }

    /// <summary>The serial reader only reads if the active window waits for a read.</summary>
    private static void FollowActiveWindow()
    {
        if (s_app is not { } app) return;
        IEnumerable<Window> windows = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows ?? [];
        if (windows.Any(w => w.IsActive && w is IScanWindow))
        {
            s_suspended?.Dispose();
            s_suspended = null;
        }
        else
        {
            s_suspended ??= app.Input.Suspend();
        }
    }

    private static void OnTextInput(Window window, TextInputEventArgs e)
    {
        if (s_app is not { KeyboardScanEnabled: true } app || e.Text is null) return;
        object? field = FocusedIn(window);
        foreach (char key in e.Text)
        {
            if (char.IsControl(key)) continue;
            Typed before = StateOf(field);
            if (app.Input.Feed(key)) s_before = before;
        }
    }

    /// <summary>Decided before any await: an Enter let through would validate the field or click the default button.</summary>
    private static async void OnKeyDown(Window window, KeyEventArgs e)
    {
        if (s_app is not { KeyboardScanEnabled: true } app) return;
        // The space in a sealed code does not press the button or checkbox that has the focus.
        if (e.Key == Key.Space && app.Input.IsReading && FocusedIn(window) is not TextBox)
        {
            e.Handled = true;
            return;
        }
        if (e.Key != Key.Enter) return;
        Typed? before = s_before;
        s_before = null;
        if (app.Input.Complete() is not { } code) return;
        e.Handled = true;
        if (before is not null) Restore(before, FocusedIn(window));
        if (window is not IScanWindow)
        {
            app.Input.Discard();
            return;
        }
        try
        {
            await app.Input.SubmitAsync(code, PosInputSource.Keyboard);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Notice like any read refusal: the sale's banner or the window's toast, without a window to close.
            app.Events.Notice(PosFormat.Explain(ex), PosNoticeKind.Warning, "scan_failed");
        }
    }

    private static object? FocusedIn(Window window) => window.FocusManager?.GetFocusedElement();

    /// <summary>The field as it was before a keystroke: its text and its selection, or a list's choice.</summary>
    private sealed record Typed(object? Field, string Text, int SelectionStart, int SelectionEnd);

    private static Typed StateOf(object? field) => field switch
    {
        TextBox box => new Typed(box, box.Text ?? string.Empty, box.SelectionStart, box.SelectionEnd),
        SelectingItemsControl list => new Typed(list, string.Empty, list.SelectedIndex, 0),
        _ => new Typed(field, string.Empty, 0, 0),
    };

    private static void Restore(Typed before, object? field)
    {
        if (!ReferenceEquals(before.Field, field)) return;
        switch (field)
        {
            case TextBox box:
                box.Text = before.Text;
                box.SelectionStart = before.SelectionStart;
                box.SelectionEnd = before.SelectionEnd;
                break;
            case SelectingItemsControl list:
                list.SelectedIndex = before.SelectionStart;
                break;
            default:
                break;
        }
    }
}
