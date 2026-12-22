using Avalonia.Controls;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Simulated adoption contract (demo): the letter page the printer would output, shown like a receipt after a sale that
/// adopts at least one animal. The animals come from the paid cart's lines that carry the Pets extension's quote; amounts
/// and date come from the post. No Sign extension, no signature collected.
/// </summary>
public partial class AdoptionContractWindow : Window
{
    /// <summary>Adopted animal and its line's amount, as the sale kept them.</summary>
    public sealed record Adopted(string Name, string Species, string Breed, Money? Amount);

    public AdoptionContractWindow(Transaction sale, IReadOnlyList<Adopted> adopted, Lang lang, Func<Money?, string> money, string when)
    {
        ArgumentNullException.ThrowIfNull(sale);
        ArgumentNullException.ThrowIfNull(adopted);
        ArgumentNullException.ThrowIfNull(lang);
        ArgumentNullException.ThrowIfNull(money);
        InitializeComponent();
        string L(string fr, string en) => lang.L(fr, en);

        Title = L($"Contrat d'adoption {sale.ReceiptNumber}", $"Adoption agreement {sale.ReceiptNumber}");
        PageTitle.Text = L("Contrat d'adoption", "Adoption agreement");
        Stamp.Text = L("Exemplaire de démonstration", "Demonstration copy");

        string customer = sale.MemberDisplayName is { Length: > 0 } member ? member : L("Client de passage", "Walk-in customer");
        AddRow(Facts, L("Facture", "Invoice"), sale.ReceiptNumber);
        AddRow(Facts, L("Date", "Date"), when);
        AddRow(Facts, L("Adoptant", "Adopter"), customer);
        AddRow(Facts, L("Employé", "Employee"), sale.CashierName);

        AnimalsHeading.Text = adopted.Count == 1 ? L("Animal adopté", "Adopted animal") : L("Animaux adoptés", "Adopted animals");
        foreach (Adopted pet in adopted)
        {
            int row = Animals.RowDefinitions.Count;
            Animals.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            string kind = string.Join(" · ", new[] { pet.Species, pet.Breed }.Where(s => s.Length > 0));
            Place(Animals, new TextBlock { Text = pet.Name, FontWeight = Avalonia.Media.FontWeight.Bold }, row, 0);
            Place(Animals, new TextBlock { Text = kind, Classes = { "soft" } }, row, 1);
            Place(Animals, new TextBlock { Text = money(pet.Amount), FontWeight = Avalonia.Media.FontWeight.Bold }, row, 2);
        }

        CommitmentsHeading.Text = L("Engagements de l'adoptant", "Adopter's commitments");
        foreach (string clause in ClausesOf(lang)) Clauses.Children.Add(new TextBlock { Text = "•  " + clause });
        AdopterSignature.Text = L("Signature de l'adoptant", "Adopter's signature");
        StoreSignature.Text = L("Pour l'animalerie", "For the store");
        Notice.Text = L("Document simulé pour la démonstration : aucune signature électronique n'est recueillie.",
            "Simulated document for the demonstration: no electronic signature is collected.");
    }

    /// <summary>The sale's adopted animals: the paid cart's lines that carry the Pets extension's quote.</summary>
    public static IReadOnlyList<Adopted> AdoptedIn(Cart? sold, Transaction sale)
    {
        ArgumentNullException.ThrowIfNull(sale);
        if (sold is null) return [];
        List<Adopted> adopted = [];
        foreach (CartLine line in sold.Lines.Where(CartAdoptions.IsAdoption))
        {
            PetSaleQuote? quote = CartAdoptions.QuoteOf(line);
            TransactionLine? paid = sale.Lines.FirstOrDefault(l => l.LineId == line.LineId);
            string name = quote?.Snapshot.Name is { Length: > 0 } quoted ? quoted : paid?.SubjectLabel ?? line.DisplayName;
            adopted.Add(new Adopted(name, Readable(quote?.Snapshot.Species), Readable(quote?.Snapshot.Breed), paid?.LineTotal ?? line.LineTotal));
        }
        return adopted;
    }

    /// <summary>Species or breed of the quote, when it is a name; an id is not shown.</summary>
    private static string Readable(string? value)
        => value is { Length: > 0 } text && !Guid.TryParse(text, out _) ? text : string.Empty;

    private static string[] ClausesOf(Lang lang) => lang.IsEnglish
        ?
        [
            "I will give the animal food, fresh water, shelter, exercise and veterinary care suited to its species.",
            "I will never mistreat, abandon or neglect the animal. If I can no longer keep it, I will contact the store first.",
            "I have received the care advice for this animal and could ask all my questions before signing.",
            "The store makes no medical or pedigree claim beyond what is written on the invoice.",
            "This agreement does not remove any warranty or recourse provided by law.",
        ]
        :
        [
            "Je donnerai à l'animal la nourriture, l'eau fraîche, l'abri, l'exercice et les soins vétérinaires propres à son espèce.",
            "Je ne maltraiterai, n'abandonnerai ni ne négligerai jamais l'animal. Si je ne peux plus le garder, je communique d'abord avec l'animalerie.",
            "J'ai reçu les conseils de soins de cet animal et j'ai pu poser toutes mes questions avant de signer.",
            "L'animalerie n'affirme aucun état de santé ni pedigree au-delà de ce qui est écrit sur la facture.",
            "Ce contrat ne supprime aucune garantie ni aucun recours prévus par la loi.",
        ];

    private static void AddRow(Grid grid, string label, string? value)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Place(grid, new TextBlock { Text = label, Classes = { "soft" } }, row, 0);
        Place(grid, new TextBlock { Text = value ?? string.Empty, FontWeight = Avalonia.Media.FontWeight.Bold }, row, 1);
    }

    private static void Place(Grid grid, Control control, int row, int column)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }
}
