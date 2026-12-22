using System.Globalization;
using Avalonia.Controls;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>Split chosen; null if the dialog is closed without splitting.</summary>
[RequiresPermission("sales.process_payment")]
public partial class SplitDialog : PosDialog
{
    /// <summary>Numbers of shares offered in one touch.</summary>
    private static readonly int[] Presets = [2, 3, 4, 5];

    private readonly Money _due;
    private readonly int _maxShares;

    /// <summary>Equal shares (<see cref="Parts"/>) or an open amount taken now (<see cref="Amount"/>), never both.</summary>
    public sealed record Split(int? Parts, Money? Amount);

    /// <param name="maxShares">Largest number of equal shares the engine accepts (<c>PreviewTender.max_even_shares</c>).</param>
    public SplitDialog(PosContext context, Money due, int maxShares) : base(context)
    {
        ArgumentNullException.ThrowIfNull(due);
        _due = due;
        _maxShares = maxShares;
        InitializeComponent();
        Title = L("Partager le paiement", "Split the payment");
        Due.Text = L("Reste à payer : ", "Left to pay: ") + Screen.Format.Money(due);
        SharesLabel.Text = L("Parts égales", "Equal shares");
        foreach (int count in Presets.Where(c => c <= maxShares))
        {
            Button preset = new() { Classes = { "action" }, Content = $"{Lang.Count(count)} {L("parts", "shares")}", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
            preset.Click += (_, _) => Close(new Split(count, null));
            PresetButtons.Children.Add(preset);
        }
        PartsLabel.Text = L($"Autre nombre de parts (2 à {Lang.Count(maxShares)})", $"Other number of shares (2 to {Lang.Count(maxShares)})");
        AmountLabel.Text = L("Ou un montant à encaisser maintenant", "Or an amount to pay now");
        FirstField = Parts;
        SetFooter(L("Partager", "Split"), ConfirmAsync);
    }

    private Task ConfirmAsync()
    {
        bool hasParts = !string.IsNullOrWhiteSpace(Parts.Text);
        bool hasAmount = !string.IsNullOrWhiteSpace(Amount.Text);
        if (hasParts == hasAmount)
        {
            Fail(L("Entrez un nombre de parts ou un montant, pas les deux.", "Enter a number of shares or an amount, not both."), hasParts ? Amount : Parts);
        }
        else if (hasParts)
        {
            if (!int.TryParse(Parts.Text!.Trim(), NumberStyles.Integer, Lang.Culture, out int count) || count < 2 || count > _maxShares)
            {
                Fail(L($"Nombre de parts : un entier de 2 à {Lang.Count(_maxShares)}.", $"Number of shares: a whole number from 2 to {Lang.Count(_maxShares)}."), Parts);
            }
            else
            {
                Close(new Split(count, null));
            }
        }
        else if (!Lang.TryRead(Amount.Text, L("Montant", "Amount"), out decimal amount, out string? error))
        {
            Fail(error!, Amount);
        }
        else if (ScreenFormat.ToCents(amount) is var cents && (cents <= 0 || cents >= _due.Cents))
        {
            Fail(L("Le montant doit être plus grand que 0 et plus petit que le reste à payer : pour tout payer, touchez le mode.",
                "The amount must be greater than 0 and less than what is left to pay: to pay it all, tap the payment method."), Amount);
        }
        else
        {
            Close(new Split(null, new Money { Cents = cents, CurrencyCode = _due.CurrencyCode }));
        }
        return Task.CompletedTask;
    }
}
