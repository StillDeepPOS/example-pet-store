using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Ui;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// A post dialog: a small window over the register (<see cref="MainShell.ShowDialogAsync{T}"/>), a few fields, and its
/// shared footer (<see cref="DialogFooter"/> named « Footer »). An error is told in the footer and outlines the faulty
/// field; never one more window. It closes with <c>Close(result)</c>; closed otherwise, the result is empty.
/// </summary>
public abstract class PosDialog : Window
{
    protected PosDialog(PosContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Context = context;
        Classes.Add("dialog");
        // A keystroke or a click in the dialog is activity at the post, as in its window.
        AddHandler(KeyDownEvent, (_, _) => Screen.NoteActivity(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, (_, _) => Screen.NoteActivity(), RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    protected PosContext Context { get; }


    protected PostScreen Screen => Context.Screen;

    protected SaleCart Cart => Context.Cart;

    protected Lang Lang => Context.Lang;

    protected string L(string french, string english) => Lang.L(french, english);

    /// <summary>First field of the dialog: it has focus on opening, its text selected.</summary>
    protected TextBox? FirstField { get; set; }

    /// <summary>The dialog's footer, named « Footer » in its AXAML; null for a dialog without a footer.</summary>
    private DialogFooter? FooterBar => this.FindControl<DialogFooter>("Footer");

    /// <summary>Footer labels and its two gestures: <paramref name="confirm"/> on confirmation, close on Cancel.</summary>
    protected void SetFooter(string confirmText, Func<Task> confirm, string? cancelText = null)
    {
        if (FooterBar is not { } footer) return;
        footer.ConfirmText = confirmText;
        footer.CancelText = cancelText ?? L("Annuler", "Cancel");
        footer.Confirmed += async (_, _) => await RunAsync(confirm);
        footer.Cancelled += (_, _) => Close();
    }

    /// <summary>
    /// On opening: never taller than the screen (a long dialog, appointment or animal record, keeps its footer visible and
    /// scrolls its content on a 1080 screen or a laptop), then focus on the first field.
    /// </summary>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (Screens.ScreenFromWindow(this) is { } screen)
        {
            double scale = screen.Scaling > 0 ? screen.Scaling : 1;
            Avalonia.PixelRect area = screen.WorkingArea;
            MaxHeight = Math.Min(MaxHeight, (area.Height / scale) - 48);
            MaxWidth = Math.Min(MaxWidth, (area.Width / scale) - 48);
            // Re-centred on the register at its bounded size, without overflowing the screen: its top and its footer stay visible.
            int width = (int)(Math.Min(Bounds.Width, MaxWidth) * scale), height = (int)(Math.Min(Bounds.Height, MaxHeight) * scale);
            Avalonia.PixelRect over = Owner is Window owner
                ? new Avalonia.PixelRect(owner.Position, Avalonia.PixelSize.FromSize(owner.Bounds.Size, scale))
                : area;
            int x = Math.Clamp(over.X + ((over.Width - width) / 2), area.X, Math.Max(area.X, area.Right - width));
            int y = Math.Clamp(over.Y + ((over.Height - height) / 2), area.Y, Math.Max(area.Y, area.Bottom - height));
            Position = new Avalonia.PixelPoint(x, y);
        }
        // Its content comes from the server after it opens and makes it taller, downward: the footer would leave a small screen.
        SizeChanged += (_, _) => KeepOnScreen();
        if (FirstField is null) return;
        FirstField.Focus();
        FirstField.SelectAll();
    }

    /// <summary>Moves the dialog up or left by what goes past the screen, its title bar included; never when it fits.</summary>
    private void KeepOnScreen()
    {
        if (Screens.ScreenFromWindow(this) is not { } screen) return;
        Avalonia.PixelRect area = screen.WorkingArea;
        Avalonia.PixelSize size = Avalonia.PixelSize.FromSize(FrameSize ?? Bounds.Size, screen.Scaling > 0 ? screen.Scaling : 1);
        Avalonia.PixelPoint kept = new(
            Math.Clamp(Position.X, area.X, Math.Max(area.X, area.Right - size.Width)),
            Math.Clamp(Position.Y, area.Y, Math.Max(area.Y, area.Bottom - size.Height)));
        if (kept != Position) Position = kept;
    }

    /// <summary>The error in the footer; the faulty field outlined in danger until it is touched again.</summary>
    protected void Fail(string message, TextBox? field = null)
    {
        if (FooterBar is { } footer) footer.Error = message;
        if (field is null) return;
        field.Classes.Add("error");
        field.Focus();
        field.TextChanged += Touched;

        void Touched(object? sender, TextChangedEventArgs e)
        {
            field.Classes.Remove("error");
            field.TextChanged -= Touched;
        }
    }

    protected void ClearError()
    {
        if (FooterBar is { } footer) footer.Error = string.Empty;
    }

    /// <summary>Confirmation that calls the server: greyed out during the call, the error cleared first.</summary>
    protected async Task RunAsync(Func<Task> confirm)
    {
        ArgumentNullException.ThrowIfNull(confirm);
        if (FooterBar is { Busy: true }) return;
        if (FooterBar is { } footer) footer.Busy = true;
        ClearError();
        try
        {
            await confirm();
        }
        finally
        {
            if (FooterBar is { } done) done.Busy = false;
        }
    }
}
