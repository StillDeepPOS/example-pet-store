using Avalonia.Controls;
using Avalonia.Interactivity;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Manual discount on the cart or a line, in one field (<see cref="DiscountEntry"/>) or one touch on a common percentage.
/// It applies to the amount before taxes and replaces the discount already set; « Retirer le rabais » removes it. What it
/// takes off, and whether it fits its base, the engine tells (<c>SalesService.PreviewDiscount</c>, asked by the sale screen).
/// </summary>
[RequiresPermission("sales.apply_discount")]
public partial class DiscountDialog : PosDialog
{
    private static readonly int[] PresetPercents = [5, 10, 15, 20];

    private readonly Money _discountBase;
    private readonly Func<DiscountEntry, Task<SalePreviewDiscountResponse?>> _preview;
    private int _typed;

    /// <summary>Discount chosen (<see cref="Entry"/>), or removal of the one that was set (<see cref="RemoveRequested"/>).</summary>
    public sealed record Choice(DiscountEntry? Entry, bool RemoveRequested, string Reason);

    /// <param name="discountBase">Pre-tax base of the cart or the line, told by the engine (<c>discount_base</c>).</param>
    /// <param name="preview">What the typed discount would take off; null when the engine does not answer.</param>
    public DiscountDialog(PosContext context, string target, Money discountBase, bool hasDiscount, Func<DiscountEntry, Task<SalePreviewDiscountResponse?>> preview)
        : base(context)
    {
        _discountBase = discountBase;
        _preview = preview;
        InitializeComponent();
        Title = L("Rabais", "Discount");
        TargetText.Text = target + L(" : ", ": ") + Screen.Format.Money(discountBase) + " " + L("avant taxes", "before taxes");
        ReasonLabel.Text = L("Raison", "Reason");
        EntryLabel.Text = L("Autre rabais (10 % ou 5,00)", "Other discount (10% or 5.00)");
        RemoveButton.Content = L("Retirer le rabais", "Remove discount");
        RemoveButton.IsVisible = hasDiscount;
        foreach (int percent in PresetPercents)
        {
            Button preset = new() { Classes = { "action" }, Content = L($"{percent} %", $"{percent}%") };
            preset.Click += async (_, _) => await RunAsync(() => ChooseAsync(DiscountEntry.Percentage(percent)));
            Presets.Children.Add(preset);
        }
        FirstField = Reason;
        SetFooter(L("Appliquer", "Apply"), ApplyAsync);
        OnReasonChanged(null, null);
    }

    private string ReasonText => (Reason.Text ?? string.Empty).Trim();

    private string ReasonMissing => L("Indiquez la raison du rabais : elle le nomme sur le reçu.", "Enter the reason for the discount: it names it on the receipt.");

    /// <summary>Without a reason, percentages and Apply stay disabled.</summary>
    private void OnReasonChanged(object? sender, TextChangedEventArgs? e)
    {
        bool reason = ReasonText.Length > 0;
        ReasonHint.Text = ReasonMissing;
        ReasonHint.IsVisible = !reason;
        foreach (Control preset in Presets.Children) preset.IsEnabled = reason;
        if (Footer is { } footer) footer.Busy = !reason;
    }

    /// <summary>The typed discount, as the engine would count it; a more recent keystroke replaces the late answer.</summary>
    private async void OnEntryChanged(object? sender, TextChangedEventArgs e)
    {
        int typed = ++_typed;
        if (string.IsNullOrWhiteSpace(Entry.Text))
        {
            PreviewText.IsVisible = false;
            return;
        }
        string? text;
        if (!TryParseEntry(Entry.Text, out DiscountEntry? entry, out string? error))
        {
            text = error;
        }
        else
        {
            SalePreviewDiscountResponse? previewed = await _preview(entry!);
            if (typed != _typed) return;
            text = previewed is null ? null : WhyNot(previewed) ?? L("Rabais : ", "Discount: ") + Screen.Format.Money(previewed.Amount);
        }
        PreviewText.Text = text;
        PreviewText.IsVisible = text is not null;
    }

    /// <summary>What prevents the discount, in the register's words; null when it fits its base.</summary>
    private string? WhyNot(SalePreviewDiscountResponse previewed)
        => previewed.CanApply ? null
            : previewed.Amount is not { Cents: > 0 }
                ? L($"Ce rabais vaut {Screen.Format.Cents(0)}.", $"This discount is worth {Screen.Format.Cents(0)}.")
                : L($"Le rabais dépasse le montant des articles avant taxes ({Screen.Format.Money(_discountBase)}).",
                    $"The discount exceeds the amount of the items before taxes ({Screen.Format.Money(_discountBase)}).");

    private Task ApplyAsync()
    {
        if (!TryParseEntry(Entry.Text, out DiscountEntry? entry, out string? error))
        {
            Fail(error!, Entry);
            return Task.CompletedTask;
        }
        return ChooseAsync(entry!);
    }

    /// <summary>The discount goes when the engine accepts it on its base and a reason names it.</summary>
    private async Task ChooseAsync(DiscountEntry entry)
    {
        if (ReasonText.Length == 0)
        {
            Fail(ReasonMissing, Reason);
            return;
        }
        if (await _preview(entry) is { } previewed && WhyNot(previewed) is { } refused)
        {
            Fail(refused, Entry);
            return;
        }
        Close(new Choice(entry, false, ReasonText));
    }

    private void OnRemove(object? sender, RoutedEventArgs e) => Close(new Choice(null, true, ReasonText));

    /// <summary>
    /// The typed discount, read in the screen's language: « % » at the end, a percentage (at most 100); otherwise an amount.
    /// </summary>
    private bool TryParseEntry(string? text, out DiscountEntry? entry, out string? error)
    {
        entry = null;
        string typed = (text ?? string.Empty).Trim();
        bool percent = typed.EndsWith('%', StringComparison.Ordinal);
        if (!Screen.Format.TryParseNumber(percent ? typed[..^1] : typed, out decimal value) || value <= 0)
        {
            error = L("Entrez un montant (5,00) ou un pourcentage (10 %).", "Enter an amount (5.00) or a percentage (10%).");
            return false;
        }
        if (percent && value > 100)
        {
            error = L("Le pourcentage ne dépasse pas 100.", "The percentage cannot exceed 100.");
            return false;
        }
        entry = percent ? DiscountEntry.Percentage(value) : DiscountEntry.Amount(ScreenFormat.ToCents(value));
        error = null;
        return true;
    }
}
