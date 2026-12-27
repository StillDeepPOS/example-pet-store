using System.Text.Json.Nodes;
using Avalonia.Controls;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;
using StatusCode = Grpc.Core.StatusCode;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>Record saved by the post after Save; null if the dialog is closed without saving.</summary>
[RequiresPermission("pets.pet.edit")]
public partial class PetEditDialog : PosDialog
{
    private readonly PetView _pet;
    private readonly Guid? _ownerMemberId;
    private readonly PetReference _reference;
    private readonly (string Value, string Label)[] _sexes;
    private List<PetOption> _traits = [];
    private Guid? _breeder;

    /// <summary>Every call this dialog makes to the POS core (PetEditDialog.Core.cs).</summary>
    private readonly PetEditCore _core;

    private PetEditDialog(PosContext context, PetView pet, Guid? ownerMemberId, PetReference reference) : base(context)
    {
        _core = new PetEditCore(context.Screen);
        _pet = pet;
        _ownerMemberId = ownerMemberId;
        _reference = reference;
        _breeder = pet.BreederMemberId;
        _sexes = [("male", L("Mâle", "Male")), ("female", L("Femelle", "Female")), ("unknown", L("Inconnu", "Unknown"))];
        InitializeComponent();
        Title = pet.Id is null ? L("Nouvel animal", "New pet") : L($"Animal - {pet.Name}", $"Pet - {pet.Name}");
        ShowLabels();

        PetName.Text = pet.Name;
        PetName.TextChanged += (_, _) => ShowHead();
        Avatar.PhotoUrl = PetPhotos.Url(pet);
        ShowHead();
        Species.ItemsSource = reference.Species.Select(reference.Label).ToList();
        Species.SelectedIndex = reference.Species.ToList().FindIndex(s => s.Id == pet.SpeciesId);
        Sex.ItemsSource = _sexes.Select(s => s.Label).ToList();
        Sex.SelectedIndex = Array.FindIndex(_sexes, s => s.Value == pet.Sex);
        Sterilized.IsChecked = pet.Sterilized;
        Coat.Text = pet.Color;
        Birth.SelectedDate = pet.BirthDate?.ToDateTime(TimeOnly.MinValue);
        Approx.IsChecked = pet.BirthDateApprox;
        Weight.Text = pet.Weight?.ToString("0.###", Lang.Culture);
        Microchip.Text = pet.Microchip;
        Allergies.Text = pet.Allergies;
        Vet.Text = pet.Vet;
        Health.Text = pet.HealthNotes;
        Notes.Text = pet.Notes;
        // « Réservé » is offered only if it is already set: it comes from a reservation, never by hand.
        List<string> states = [L("Chez son propriétaire", "With owner"), L("À adopter", "Up for adoption")];
        if (pet.SaleState == PetSaleState.Reserved) states.Add(L("Réservé", "Reserved"));
        SaleState.ItemsSource = states;
        SaleState.SelectedIndex = (int)pet.SaleState;
        ReadyOn.SelectedDate = pet.ReadyOn?.ToDateTime(TimeOnly.MinValue);
        SalePrice.Text = pet.SalePriceCents is { } price ? Lang.AmountInput(price) : string.Empty;
        BreederButton.IsVisible = pet.BreederMemberId is null;
        FillForSpecies(keepBreed: true);
        ShowSale();
        FirstField = PetName;
        SetFooter(L("Enregistrer", "Save"), SaveAsync);
        _ = ReadBreederAsync();
    }

    /// <summary>
    /// Opens the record; the reference lists (species, breeds, traits) are read first: a read refusal
    /// (<see cref="RpcException"/>) goes up to the caller, the dialog does not open.
    /// </summary>
    /// <param name="ownerMemberId">Owner of a new animal; null for an edit.</param>
    public static async Task<Document?> ShowAsync(PosContext context, PetView pet, Guid? ownerMemberId)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(pet);
        PetReference reference = await PetReference.LoadAsync(context.Screen, context.Lang);
        return await context.ShowDialogAsync<Document>(new PetEditDialog(context, pet, ownerMemberId, reference));
    }

    private void ShowLabels()
    {
        NameLabel.Text = L("Nom", "Name");
        SpeciesLabel.Text = L("Espèce", "Species");
        BreedLabel.Text = L("Race (tapez un nom pour en ajouter une)", "Breed (type a name to add one)");
        SexLabel.Text = L("Sexe", "Sex");
        Sterilized.Content = L("Stérilisé", "Spayed or neutered");
        ColorLabel.Text = L("Couleur", "Color");
        BirthLabel.Text = L("Date de naissance", "Date of birth");
        Approx.Content = L("Date approximative", "Approximate date");
        WeightLabel.Text = L("Poids (kg)", "Weight (kg)");
        ChipLabel.Text = L("Micropuce (15 chiffres)", "Microchip (15 digits)");
        AllergiesLabel.Text = L("Allergies", "Allergies");
        VetLabel.Text = L("Vétérinaire", "Veterinarian");
        TraitsLabel.Text = L("Caractéristiques", "Traits");
        HealthLabel.Text = L("Notes de santé", "Health notes");
        NotesLabel.Text = L("Notes", "Notes");
        SaleTitle.Text = L("Vente et provenance", "Sale and origin");
        StateLabel.Text = L("État", "State");
        ReadyLabel.Text = L("Prêt à partir le (vide : disponible)", "Ready to leave on (empty: available)");
        BreederButton.Content = L("Choisir l'éleveur", "Choose breeder");
        PriceLabel.Text = L("Frais d'adoption", "Adoption fee");
        SkuLabel.Text = L("Code du produit associé (vide : choix automatique)", "Linked product code (empty: automatic)");
    }

    /// <summary>Name typed, or « Nouvel animal », next to the avatar.</summary>
    private void ShowHead()
    {
        string name = PetName.Text?.Trim() is { Length: > 0 } typed ? typed : L("Nouvel animal", "New pet");
        HeadName.Text = name;
        Avatar.PetName = name;
    }

    private Guid? ChosenSpecies => Species.SelectedIndex >= 0 ? _reference.Species[Species.SelectedIndex].Id : null;

    private void OnSpeciesChanged(object? sender, SelectionChangedEventArgs e) => FillForSpecies(keepBreed: false);

    private void OnSaleStateChanged(object? sender, SelectionChangedEventArgs e) => ShowSale();

    /// <summary>Fee and sale item are typed only for an animal up for adoption.</summary>
    private void ShowSale() => SalePanel.IsVisible = SaleState.SelectedIndex == (int)PetSaleState.ForSale;

    /// <summary>Breeds and traits of the species; checked traits that still apply stay checked.</summary>
    private void FillForSpecies(bool keepBreed)
    {
        // Also called by InitializeComponent (SelectionChanged) before the record is filled.
        if (_reference is null) return;
        Guid? species = ChosenSpecies;
        List<PetOption> breeds = [.. _reference.BreedsOf(species)];
        Breed.ItemsSource = breeds.Select(_reference.Label).ToList();
        if (keepBreed) Breed.Text = breeds.FirstOrDefault(b => b.Id == _pet.BreedId) is { } kept ? _reference.Label(kept) : Breed.Text;
        else Breed.Text = string.Empty;

        HashSet<Guid> chosen = _traits.Count == 0
            ? [.. _pet.Traits]
            : [.. Traits.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (Guid)c.Tag!)];
        _traits = [.. _reference.TraitsOf(species)];
        Traits.Children.Clear();
        foreach (PetOption trait in _traits)
        {
            Traits.Children.Add(new CheckBox
            {
                Content = _reference.Label(trait) + (_reference.IsAlert(trait.Id) ? " (!)" : string.Empty),
                IsChecked = chosen.Contains(trait.Id),
                Tag = trait.Id,
            });
        }
    }

    /// <summary>Name of the original breeder read from the post; unreadable, the record says « Éleveur enregistré ».</summary>
    private async Task ReadBreederAsync()
    {
        string? name = null;
        if (_pet.BreederMemberId is { } id)
        {
            name = await _core.MemberNameAsync(id);
        }
        ShowBreeder(name);
    }

    private void ShowBreeder(string? name)
        => BreederText.Text = L("Éleveur d'origine : ", "Original breeder: ")
            + (name ?? (_breeder is not null ? L("Éleveur enregistré", "Breeder recorded") : L("Non renseigné", "Not specified")));

    private async void OnChooseBreeder(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (await CustomerPickerDialog.ShowAsync(Context, L("Éleveur d'origine", "Original breeder")) is not { } breeder) return;
        _breeder = breeder.Id;
        ShowBreeder(breeder.DisplayName);
    }

    private async Task SaveAsync()
    {
        int saleState = SaleState.SelectedIndex;
        if (_pet.Id is null && _ownerMemberId is null && saleState != (int)PetSaleState.ForSale)
        {
            Fail(L("Choisissez d'abord le client propriétaire.", "Choose the owner customer first."));
            return;
        }
        if (string.IsNullOrWhiteSpace(PetName.Text) || ChosenSpecies is not { } species)
        {
            Fail(L("Le nom et l'espèce sont obligatoires.", "The name and the species are required."), PetName);
            return;
        }
        decimal? weight = null;
        if (!string.IsNullOrWhiteSpace(Weight.Text))
        {
            if (!Lang.TryParseQuantity(Weight.Text, out decimal kg) || kg < 0)
            {
                Fail(L("Poids invalide.", "Invalid weight: type it without a thousands separator (12.5)."), Weight);
                return;
            }
            weight = kg;
        }
        try
        {
            long? productId = _pet.SaleProductId;
            long? salePrice = _pet.SalePriceCents;
            if (saleState == (int)PetSaleState.ForSale)
            {
                if (!Screen.Format.TryParseNumber(SalePrice.Text, out decimal amount) || amount < 0)
                {
                    Fail(L("Prix invalide.", "Invalid price."), SalePrice);
                    return;
                }
                salePrice = ScreenFormat.ToCents(amount);
                if (!string.IsNullOrWhiteSpace(SaleSku.Text))
                {
                    if (await _core.ActiveProductIdAsync(SaleSku.Text.Trim()) is not { } product)
                    {
                        Fail(L("Produit introuvable.", "Product not found."), SaleSku);
                        return;
                    }
                    productId = product;
                }
            }
            Guid? breed = await BreedAsync(species);
            PetView pet = _pet with
            {
                Name = PetName.Text!,
                ReadyOn = ReadyOn.SelectedDate is { } ready ? DateOnly.FromDateTime(ready) : null,
                BreederMemberId = _breeder,
                SaleState = (PetSaleState)saleState,
                SalePriceCents = salePrice,
                SaleProductId = productId,
                SpeciesId = species,
                BreedId = breed,
                Sex = Sex.SelectedIndex >= 0 ? _sexes[Sex.SelectedIndex].Value : null,
                Sterilized = Sterilized.IsChecked == true,
                BirthDate = Birth.SelectedDate is { } born ? DateOnly.FromDateTime(born) : null,
                BirthDateApprox = Approx.IsChecked == true,
                Color = Coat.Text ?? string.Empty,
                Weight = weight,
                Microchip = Microchip.Text ?? string.Empty,
                Traits = [.. Traits.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (Guid)c.Tag!)],
                Allergies = Allergies.Text ?? string.Empty,
                Vet = Vet.Text ?? string.Empty,
                HealthNotes = Health.Text ?? string.Empty,
                Notes = Notes.Text ?? string.Empty,
            };
            Close(await _core.SaveAsync(pet, pet.Id is null ? _ownerMemberId : null));
        }
        catch (RpcException ex)
        {
            Fail(Screen.Explain(ex));
        }
    }

    /// <summary>Breed chosen, or created under the species when the typed name does not exist.</summary>
    private async Task<Guid?> BreedAsync(Guid species)
    {
        string typed = Breed.Text?.Trim() ?? string.Empty;
        if (typed.Length == 0) return null;
        if (_reference.BreedsOf(species).FirstOrDefault(b => string.Equals(_reference.Label(b), typed, StringComparison.OrdinalIgnoreCase)
            || string.Equals(b.BaseLabel, typed, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            return known.Id;
        }
        return await _core.CreateBreedAsync(species, typed);
    }
}
