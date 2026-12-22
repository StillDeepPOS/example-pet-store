using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>An animal's state as a chip on its photo (available, reserved, ready on…, adopted).</summary>
public sealed record AdoptionBadge(string Label, string Tone)
{
    public bool Free => Tone == "free";
    public bool Held => Tone == "held";
    public bool Wait => Tone == "wait";
    public bool Done => Tone == "done";
}

/// <summary>An adoption quality of the record; an alert stands out by its colour.</summary>
public sealed record AdoptionTrait(string Label, bool Alert);

/// <summary>A gallery card: what the card shows of an animal, already in the post's language.</summary>
public sealed record AdoptionCard(
    PetView Pet, string Name, string? PhotoUrl, string Kind, string Looks, string Age, string? Price,
    IReadOnlyList<AdoptionBadge> Badges, IReadOnlyList<AdoptionTrait> Traits, string? Held,
    string AdoptText, bool CanAdopt, string? AdoptTip, bool CanReserve, string ReserveText, string SheetText)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// Adoption tab's gallery: animals of the Pets extension (<c>pets.sale_list</c>), their qualities (<c>pets.trait</c> with
/// <c>adoption: true</c>, alerts with <c>alert: true</c>), and an animal's record. « Adopter » puts the animal in the shared
/// sale at its record's price (quote <c>pets.sale</c>); fee, taxes and total come from the engine. The contract comes out
/// simulated with the receipt, without an extra screen.
/// </summary>
public partial class AdoptionGallery : PosView
{
    /// <summary>Maximum re-reads after a sale, and their interval: the receipt arrives before the animal's transfer.</summary>
    private const int AdoptedRetries = 5;

    private static readonly TimeSpan AdoptedRetryDelay = TimeSpan.FromMilliseconds(600);

    /// <summary>Every call this gallery makes to the POS core and the Pets extension (AdoptionGallery.Core.cs).</summary>
    private readonly AdoptionCore _core;

    private readonly List<PetView> _pets = [];

    /// <summary>Cursor of the page where each animal was read: the opened animal is re-read alone.</summary>
    private readonly Dictionary<Guid, Guid?> _pageOf = [];

    private PetReference? _reference;
    private Guid? _next;
    private bool _loaded;
    private bool _busy;
    private Guid? _species;

    /// <summary>Animal opened as a record (null: the gallery), its page's cursor, its breeder and its adopter.</summary>
    private PetView? _pet;
    private Guid? _petPage;
    private string? _breeder;
    private string? _adopter;

    /// <summary>Each record opening changes generation: a late read does not apply to another record.</summary>
    private int _sheet;

    /// <summary>Animals of the sale in progress, kept to follow their adoption once the sale is finished.</summary>
    private Guid[] _adopting = [];
    private Transaction? _lastSale;
    private bool _shown;

    public AdoptionGallery(PosContext context) : base(context)
    {
        _core = new AdoptionCore(context.Screen, context.Cart);
        InitializeComponent();
        GalleryTitle.Text = L("Adoption", "Adoption");
        Search.PlaceholderText = L("Chercher un animal", "Search a pet");
        NewText.Text = L("Nouvel animal", "New animal");
        ReservedTitle.Text = L("Réservations en cours", "Current reservations");
        RecentTitle.Text = L("Adoptions récentes", "Recent adoptions");
        MoreButton.Content = L("Afficher la suite", "Load more");
        BackText.Text = L("Tous les animaux", "All animals");
        FeeLabel.Text = L("Frais d'adoption", "Adoption fee");
        SheetNoPrice.Text = L("À renseigner", "Not set");
        SheetReserveText.Text = L("Réserver", "Reserve");
        SheetRelease.Content = L("Libérer", "Release");
        IdentityTitle.Text = L("Identité", "Identity");
        HealthTitle.Text = L("Santé", "Health");
        TemperamentTitle.Text = L("Caractère", "Temperament");
        NoTraits.Text = L("Aucune qualité inscrite.", "No qualities recorded.");
        OriginTitle.Text = L("Provenance et documents", "Origin and documents");
        ContractDoc.Text = L("Contrat d'adoption : imprimé avec le reçu, signé à la main", "Adoption contract: printed with the receipt, signed by hand");
        EditButton.Content = L("Modifier la fiche", "Edit the record");
        Cart.Changed += OnCartChanged;
        Summary.Text = L("Lecture des animaux…", "Reading the animals…");
    }

    private DateOnly Today => _reference?.Today ?? DateOnly.MinValue;

    /// <summary>The tab shows: the gallery is read again (the business day and the reservations may have changed).</summary>
    public override async Task ShownAsync()
    {
        _shown = true;
        await RunAsync(ReloadAsync);
    }

    public override void Hidden() => _shown = false;

    /// <summary>A finished sale: the adopted animals leave the gallery; an added adoption line changes its button.</summary>
    private void OnCartChanged() => Dispatcher.UIThread.Post(async () =>
    {
        // A finished sale leaves an empty cart: only a cart with lines replaces the tracked list.
        if (Cart.Current is { Lines.Count: > 0 } open) _adopting = [.. open.Lines.Select(CartAdoptions.AnimalOf).OfType<Guid>()];
        if (Cart.LastSale is { } done && !ReferenceEquals(done, _lastSale))
        {
            _lastSale = done;
            Guid[] sold = _adopting;
            _adopting = [];
            if (_shown) await RunAsync(() => ReloadUntilAdoptedAsync(sold));
        }
        Render();
    });

    /// <summary>After a sale, the gallery is read again until its animals are adopted (a few tries).</summary>
    private async Task ReloadUntilAdoptedAsync(Guid[] sold)
    {
        await ReloadAsync();
        for (int attempt = 0; attempt < AdoptedRetries && Waiting.Any(p => p.Id is { } id && sold.Contains(id)); attempt++)
        {
            await Task.Delay(AdoptedRetryDelay);
            await ReloadAsync();
        }
    }

    /// <summary>First page read again; the opened animal is re-read by its id; gone, the gallery comes back.</summary>
    private async Task ReloadAsync()
    {
        _reference = await PetReference.LoadAsync(Screen, Lang);
        _pets.Clear();
        _pageOf.Clear();
        _next = null;
        PetPage first = await PageAsync();
        _loaded = true;
        if (_pet?.Id is { } id)
        {
            int sheet = _sheet;
            PetView? fresh = await PetPages.ReadAgainAsync(id, _petPage, first, ReadPageAsync);
            if (sheet != _sheet) return;
            _pet = fresh;
        }
        Render();
    }

    private async Task<PetPage> PageAsync()
    {
        Guid? after = _next;
        PetPage page = await ReadPageAsync(after);
        foreach (PetView pet in page.Pets)
        {
            _pets.Add(pet);
            if (pet.Id is { } id) _pageOf[id] = after;
        }
        _next = page.Next;
        return page;
    }

    /// <summary>One page of the animals to adopt; an unreadable answer from the extension shows an error and an empty page.</summary>
    private async Task<PetPage> ReadPageAsync(Guid? after)
    {
        if (await _core.ReadPageAsync(after) is { } page) return page;
        ShowError(L("Liste indisponible.", "Animal list unavailable."));
        return new PetPage([], null);
    }

    /// <summary>Animals waiting for a family (adopted excluded).</summary>
    private List<PetView> Waiting => [.. _pets.Where(p => !p.IsAdopted)];

    private List<PetView> Shown()
    {
        string search = Search.Text?.Trim() ?? string.Empty;
        return [.. Waiting
            .Where(p => _species is null || p.SpeciesId == _species)
            .Where(p => search.Length == 0 || p.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))];
    }

    private List<PetView> Reserved() => [.. Waiting.Where(p => p.SaleState == PetSaleState.Reserved)];

    private List<PetView> Recent() => [.. _pets.Where(p => p.IsAdopted).OrderByDescending(p => p.AdoptedAt).Take(5)];

    /// <summary>The gallery, or the opened animal's record.</summary>
    private void Render()
    {
        Gallery.IsVisible = _pet is null;
        Sheet.IsVisible = _pet is not null;
        if (_pet is { } pet) RenderSheet(pet);
        else RenderGallery();
    }

    private void RenderGallery()
    {
        Summary.Text = SummaryText();
        NewButton.IsEnabled = !_busy;
        RenderSpecies();
        List<PetView> shown = Shown();
        Cards.ItemsSource = shown.Select(CardOf).ToList();
        EmptyText.IsVisible = _loaded && shown.Count == 0;
        EmptyText.Text = L("Aucun animal ne correspond.", "No animal matches.");
        FillRows(ReservedBox, ReservedRows, Reserved(), ReservationLine);
        FillRows(RecentBox, RecentRows, Recent(), AdoptedLine);
        MoreButton.IsVisible = _next is not null;
        MoreButton.IsEnabled = !_busy;
    }

    /// <summary>Species chips: « Tous », then each species and its number of animals; they wrap.</summary>
    private void RenderSpecies()
    {
        SpeciesChips.Children.Clear();
        AddChip(null, L("Tous", "All"), Waiting.Count);
        IEnumerable<(Guid Id, string Label, int Count)> species = Waiting.Where(p => p.SpeciesId is not null).GroupBy(p => p.SpeciesId!.Value)
            .Select(g => (g.Key, _reference?.LabelOf(g.Key) ?? string.Empty, g.Count()))
            .Where(s => s.Item2.Length > 0)
            .OrderByDescending(s => s.Item3).ThenBy(s => s.Item2, Lang.Names);
        foreach ((Guid id, string label, int count) in species) AddChip(id, label, count);

        void AddChip(Guid? id, string label, int count)
        {
            ToggleButton chip = new() { Classes = { "chip" }, IsChecked = _species == id, Content = string.Create(Lang.Culture, $"{label}  {count}") };
            chip.Click += (_, _) =>
            {
                _species = id;
                RenderGallery();
            };
            SpeciesChips.Children.Add(chip);
        }
    }

    private AdoptionCard CardOf(PetView pet) => new(
        pet, pet.Name, PetPhotos.Url(pet), Kind(pet), Looks(pet), AgeLine(pet),
        pet.SalePriceCents is { } price ? Screen.Format.Cents(price) : null,
        Badges(pet), Traits(pet), pet.SaleState == PetSaleState.Reserved ? ReservationLine(pet) : null,
        InCart(pet) ? L("Dans le panier", "In the cart") : L("Adopter", "Adopt"), CanAdopt(pet), AdoptBlock(pet),
        pet.SaleState == PetSaleState.ForSale && !_busy, L("Réserver", "Reserve"), L("Fiche", "Details"));

    /// <summary>Rows of a list (reservations, recent adoptions): thumbnail, name, status line; a touch opens the record.</summary>
    private void FillRows(Border box, StackPanel rows, List<PetView> pets, Func<PetView, string> line)
    {
        box.IsVisible = pets.Count > 0;
        rows.Children.Clear();
        foreach (PetView pet in pets)
        {
            Grid content = new() { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
            content.Children.Add(new Ui.PetAvatar { PetName = pet.Name, PhotoUrl = PetPhotos.Url(pet), Width = 36, Height = 36, CornerRadius = new Avalonia.CornerRadius(10) });
            StackPanel texts = new() { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            texts.Children.Add(new TextBlock { Text = pet.Name, FontWeight = Avalonia.Media.FontWeight.Bold });
            texts.Children.Add(new TextBlock { Text = line(pet), Classes = { "muted" }, FontSize = 12 });
            Grid.SetColumn(texts, 1);
            content.Children.Add(texts);
            Ui.Icon go = new() { Kind = "droite", Size = 16, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            Grid.SetColumn(go, 2);
            content.Children.Add(go);
            Button row = new() { Classes = { "pet-row" }, Content = content };
            row.Click += async (_, _) => await OpenSheetAsync(pet);
            rows.Children.Add(row);
        }
    }

    /// <summary>« 15 animaux cherchent une famille. 1 est réservé, 2 ne sont pas encore prêts. »</summary>
    private string SummaryText()
    {
        if (!_loaded) return L("Lecture des animaux…", "Reading the animals…");
        int all = Waiting.Count;
        int held = Reserved().Count;
        int later = Waiting.Count(p => p.IsNotReady(Today));
        string head = all switch
        {
            0 => L("Aucun animal ne cherche de famille pour l'instant.", "No animal is looking for a family right now."),
            1 => L("1 animal cherche une famille.", "1 animal is looking for a family."),
            _ => L($"{all} animaux cherchent une famille.", $"{all} animals are looking for a family."),
        };
        List<string> parts = [];
        if (held > 0) parts.Add(held == 1 ? L("1 est réservé", "1 is reserved") : L($"{held} sont réservés", $"{held} are reserved"));
        if (later > 0) parts.Add(later == 1 ? L("1 n'est pas encore prêt", "1 is not ready yet") : L($"{later} ne sont pas encore prêts", $"{later} are not ready yet"));
        return parts.Count == 0 ? head : $"{head} {Capitalize(string.Join(", ", parts))}.";
    }

    private List<AdoptionBadge> Badges(PetView pet)
    {
        if (pet.IsAdopted) return [new(L("Adopté", "Adopted"), "done")];
        List<AdoptionBadge> badges = [];
        if (pet.SaleState == PetSaleState.Reserved) badges.Add(new(HeldElsewhere(pet) ? L("En vente", "In a sale") : L("Réservé", "Reserved"), "held"));
        else if (!pet.IsNotReady(Today)) badges.Add(new(L("Disponible", "Available"), "free"));
        if (pet.IsNotReady(Today) && pet.ReadyOn is { } ready) badges.Add(new(L("Prêt le ", "Ready on ") + ShortDate(ready), "wait"));
        return badges;
    }

    /// <summary>Adoption qualities (<c>adoption: true</c>) and alerts (<c>alert: true</c>) of the record, alerts first.</summary>
    private List<AdoptionTrait> Traits(PetView pet)
    {
        if (_reference is null) return [];
        List<AdoptionTrait> traits = [];
        foreach (Guid id in pet.Traits)
        {
            if (_reference.Traits.FirstOrDefault(t => t.Id == id) is not { } trait) continue;
            bool alert = _reference.IsAlert(id);
            bool adoption = trait.Values["adoption"] is JsonValue v && v.TryGetValue(out bool yes) && yes;
            if (alert || adoption) traits.Add(new(alert ? "! " + trait.Label : trait.Label, alert));
        }
        return [.. traits.OrderByDescending(t => t.Alert)];
    }

    private string Kind(PetView pet)
        => string.Join(", ", new[] { _reference?.LabelOf(pet.SpeciesId), _reference?.LabelOf(pet.BreedId) }.Where(s => !string.IsNullOrEmpty(s)));

    /// <summary>« Femelle, pelage sable »: the record's sex and coat.</summary>
    private string Looks(PetView pet)
    {
        string? sex = SexText(pet);
        string? coat = string.IsNullOrWhiteSpace(pet.Color) ? null : L($"pelage {pet.Color.Trim().ToLower(Lang.Culture)}", $"{pet.Color.Trim().ToLower(Lang.Culture)} coat");
        return Capitalize(string.Join(", ", new[] { sex, coat }.Where(s => !string.IsNullOrEmpty(s))));
    }

    private string? SexText(PetView pet) => pet.Sex?.Trim().ToUpperInvariant() switch
    {
        "F" or "FEMALE" or "FEMELLE" => L("Femelle", "Female"),
        "M" or "MALE" or "MÂLE" => L("Mâle", "Male"),
        null or "" => null,
        _ => pet.Sex,
    };

    private string Sterile(PetView pet) => Lang.IsEnglish ? "Spayed or neutered" : SexText(pet) == "Femelle" ? "Stérilisée" : "Stérilisé";

    private string? AgeText(PetView pet) => pet.Age(Today, Lang.Culture.Name);

    /// <summary>« Environ 4 mois, née vers le 13 août 2026 »; the age is only for display.</summary>
    private string AgeLine(PetView pet)
    {
        if (pet.BirthDate is not { } born) return string.Empty;
        string? age = AgeText(pet);
        string date = Lang.IsEnglish
            ? (pet.BirthDateApprox ? "born around " : "born ") + LongDate(born)
            : SexText(pet) switch
            {
                "Femelle" => "née ",
                "Mâle" => "né ",
                _ => "naissance ",
            } + (pet.BirthDateApprox ? "vers le " : "le ") + LongDate(born);
        return Capitalize(age is null ? date : $"{age}, {date}");
    }

    private string LongDate(DateOnly day) => day.ToString(Lang.IsEnglish ? "MMMM d, yyyy" : "d MMMM yyyy", Lang.Culture);

    private string ShortDate(DateOnly day) => day.ToString(Lang.IsEnglish ? "MMMM d" : "d MMMM", Lang.Culture);

    /// <summary>Day of an instant in the post's time (its time zone), never the machine's.</summary>
    private string ShortDate(DateTimeOffset moment)
        => ShortDate(DateOnly.FromDateTime(AgendaDays.Local(Screen, Google.Protobuf.WellKnownTypes.Timestamp.FromDateTimeOffset(moment))));

    private string ReservationLine(PetView pet)
        => HeldElsewhere(pet) ? L("Dans une vente en cours", "In a sale in progress")
            : pet.ReservedUntil is { } until ? L($"Réservé jusqu'au {ShortDate(until)}", $"Reserved until {ShortDate(until)}") : L("Réservé", "Reserved");

    private string AdoptedLine(PetView pet)
        => pet.AdoptedAt is { } at ? L($"Adopté le {ShortDate(at)}", $"Adopted on {ShortDate(at)}") : L("Adopté", "Adopted");

    /// <summary>What prevents adopting, told by the Pets extension (<see cref="PetView.AdoptionBlock"/>).</summary>
    private PetAdoptionBlock Block(PetView pet) => pet.AdoptionBlock(Today, InCart(pet));

    private bool HeldElsewhere(PetView pet) => Block(pet) == PetAdoptionBlock.HeldBySale;

    /// <summary>This animal's adoption is already in the sale: by its id and the pets.sale quote, never by its name.</summary>
    private bool InCart(PetView pet) => pet.Id is { } id && CartAdoptions.Holds(Cart.Current, id);

    private bool CanAdopt(PetView pet) => !_busy && Block(pet) == PetAdoptionBlock.None;

    /// <summary>Reason for a disabled Adopt, told on hover.</summary>
    private string? AdoptBlock(PetView pet)
        => Block(pet) switch
        {
            PetAdoptionBlock.HeldBySale => L("Dans une vente en cours sur un poste : terminez-la ou annulez-la d'abord", "In a sale in progress on a register: finish or cancel it first"),
            PetAdoptionBlock.NotReady when pet.ReadyOn is { } ready => L($"Prêt à partir le {ShortDate(ready)}", $"Ready to leave on {ShortDate(ready)}"),
            PetAdoptionBlock.FeeMissing => L("Frais d'adoption à renseigner sur la fiche", "Adoption fee missing on the record"),
            PetAdoptionBlock.Adopted => L("Déjà adopté", "Already adopted"),
            PetAdoptionBlock.NotForAdoption => L("Pas à l'adoption", "Not for adoption"),
            _ => null,
        };

    private string Capitalize(string text) => text.Length == 0 ? text : char.ToUpper(text[0], Lang.Culture) + text[1..];

    /// <summary>The opened animal's record: large photo, fee and gestures, then identity, health, character, origin.</summary>
    private void RenderSheet(PetView pet)
    {
        SheetPhoto.PetName = pet.Name;
        SheetPhoto.PhotoUrl = PetPhotos.Url(pet);
        SheetBadges.Children.Clear();
        foreach (AdoptionBadge badge in Badges(pet))
        {
            Border shown = new() { Classes = { "badge", badge.Tone }, Child = new TextBlock { Text = badge.Label } };
            SheetBadges.Children.Add(shown);
        }
        SheetName.Text = pet.Name;
        SheetKind.Text = Kind(pet);
        SheetHeld.IsVisible = pet.SaleState == PetSaleState.Reserved;
        SheetHeld.Text = ReservationLine(pet);
        SheetPrice.IsVisible = pet.SalePriceCents is not null;
        SheetPriceText.Text = pet.SalePriceCents is { } price ? Screen.Format.Cents(price) : null;
        SheetNoPrice.IsVisible = pet.SalePriceCents is null;
        SheetReserve.IsVisible = pet.SaleState == PetSaleState.ForSale;
        SheetRelease.IsVisible = pet.ReservationId is not null;
        SheetAdopt.IsVisible = !pet.IsAdopted;
        SheetAdopt.IsEnabled = CanAdopt(pet);
        ToolTip.SetTip(SheetAdopt, AdoptBlock(pet));
        SheetAdoptText.Text = InCart(pet) ? L("Dans le panier", "In the cart") : L($"Adopter {pet.Name}", $"Adopt {pet.Name}");
        SheetReserve.IsEnabled = SheetRelease.IsEnabled = EditButton.IsEnabled = !_busy;

        Facts(IdentityFacts,
            (L("Naissance", "Born"), pet.BirthDate is { } born
                ? LongDate(born) + (AgeText(pet) is { Length: > 0 } age ? $"  ({age}{(pet.BirthDateApprox ? L(", date approximative", ", approximate date") : string.Empty)})" : string.Empty)
                : null),
            (L("Sexe", "Sex"), SexText(pet)),
            (L("Taille", "Size"), pet.Size),
            (L("Pelage", "Coat"), pet.Color),
            (L("Poids", "Weight"), pet.Weight is { } weight ? weight.ToString("0.##", Lang.Culture) : null));
        Facts(HealthFacts,
            (Sterile(pet), pet.Sterilized ? L("Oui", "Yes") : L("Non", "No")),
            (L("Puce", "Microchip"), pet.Microchip),
            (L("Vétérinaire", "Vet"), pet.Vet),
            (L("Allergies", "Allergies"), pet.Allergies));
        HealthNotes.IsVisible = !string.IsNullOrWhiteSpace(pet.HealthNotes);
        HealthNotes.Text = L("Notes de santé : ", "Health notes: ") + pet.HealthNotes;

        List<AdoptionTrait> traits = Traits(pet);
        SheetTraits.Children.Clear();
        foreach (AdoptionTrait trait in traits)
        {
            Border shown = new() { Classes = { "trait" }, Child = new TextBlock { Text = trait.Label } };
            shown.Classes.Set("alert", trait.Alert);
            SheetTraits.Children.Add(shown);
        }
        NoTraits.IsVisible = traits.Count == 0;
        SheetNotes.IsVisible = !string.IsNullOrWhiteSpace(pet.Notes);
        SheetNotes.Text = L("Notes : ", "Notes: ") + pet.Notes;

        BreederText.IsVisible = _breeder is { Length: > 0 };
        BreederText.Text = L("Éleveur : ", "Breeder: ") + _breeder;
        AdopterText.IsVisible = _adopter is { Length: > 0 };
        AdopterText.Text = (pet.AdoptedAt is { } at ? L($"Adoptant, le {ShortDate(at)} : ", $"Adopter, on {ShortDate(at)}: ") : L("Adoptant : ", "Adopter: ")) + _adopter;
        RecordDoc.Text = L($"Fiche de {pet.Name} : remise avec le contrat", $"{pet.Name}'s record: handed over with the contract");
    }

    /// <summary>Facts of a record box; an empty fact is not shown.</summary>
    private static void Facts(Grid grid, params (string Label, string? Value)[] facts)
    {
        grid.Children.Clear();
        grid.RowDefinitions.Clear();
        foreach ((string label, string? value) in facts.Where(f => !string.IsNullOrWhiteSpace(f.Value)))
        {
            int row = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            TextBlock name = new() { Text = label, Classes = { "muted" } };
            TextBlock shown = new() { Text = value, FontWeight = Avalonia.Media.FontWeight.SemiBold, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            Grid.SetRow(name, row);
            Grid.SetRow(shown, row);
            Grid.SetColumn(shown, 1);
            grid.Children.Add(name);
            grid.Children.Add(shown);
        }
    }

    private async Task OpenSheetAsync(PetView pet)
    {
        int sheet = ++_sheet;
        _pet = pet;
        _petPage = pet.Id is { } opened && _pageOf.TryGetValue(opened, out Guid? page) ? page : null;
        _breeder = null;
        _adopter = null;
        Render();
        string? breeder = null;
        if (pet.BreederMemberId is { } id)
        {
            breeder = await _core.MemberNameAsync(id);
        }
        if (sheet != _sheet) return;
        _breeder = breeder;
        string? adopter = pet.IsAdopted ? await _core.AdopterNameAsync(pet) : null;
        if (sheet != _sheet) return;
        _adopter = adopter;
        Render();
    }

    private void OnBack(object? sender, RoutedEventArgs e)
    {
        // The reads still in progress for the record left no longer apply.
        _sheet++;
        _pet = null;
        _petPage = null;
        Render();
    }

    private static PetView? PetOf(object? sender) => (sender as Control)?.DataContext is AdoptionCard card ? card.Pet : null;

    private async void OnAdopt(object? sender, RoutedEventArgs e)
    {
        if (PetOf(sender) is { } pet) await AdoptAsync(pet);
    }

    private async void OnReserve(object? sender, RoutedEventArgs e)
    {
        if (PetOf(sender) is { } pet) await ReserveAsync(pet);
    }

    private async void OnOpenSheet(object? sender, RoutedEventArgs e)
    {
        if (PetOf(sender) is { } pet) await OpenSheetAsync(pet);
    }

    private async void OnSheetAdopt(object? sender, RoutedEventArgs e)
    {
        if (_pet is { } pet) await AdoptAsync(pet);
    }

    private async void OnSheetReserve(object? sender, RoutedEventArgs e)
    {
        if (_pet is { } pet) await ReserveAsync(pet);
    }

    private async void OnSheetRelease(object? sender, RoutedEventArgs e)
    {
        if (_pet is not { } pet) return;
        await RunAsync(async () =>
        {
            await _core.ReleaseAsync(pet);
            await ReloadAsync();
        });
    }

    private async void OnEdit(object? sender, RoutedEventArgs e)
    {
        if (_pet?.Id is not { } id) return;
        await RunAsync(async () =>
        {
            await PetSheets.OpenAsync(Context, id);
            await ReloadAsync();
        });
    }

    private async void OnNew(object? sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        await PetSheets.NewForSaleAsync(Context);
        await ReloadAsync();
    });

    private async void OnMore(object? sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        await PageAsync();
        Render();
    });

    private void OnSearch(object? sender, TextChangedEventArgs e)
    {
        if (_pet is null) RenderGallery();
    }

    /// <summary>
    /// Adopt: the sale takes a customer (the Pets extension requires it; chosen here if missing), then the animal enters it at
    /// its record's price, marked pets.sale: the extension makes the quote and refuses an animal reserved for another
    /// customer. The rest (discounts, supplies, payment, receipt) is the register's.
    /// </summary>
    private Task AdoptAsync(PetView pet) => RunAsync(async () =>
    {
        if (InCart(pet) || pet.SaleProductId is not { } product || pet.SalePriceCents is not { } price) return;
        if (Cart.Current is not { MemberId.Length: > 0 })
        {
            if (await CustomerPickerDialog.ShowAsync(Context, L("Choisir comme adoptant", "Choose as adopter"), L($"Qui adopte {pet.Name} ?", $"Who is adopting {pet.Name}?")) is not { } adopter) return;
            CartResponse? attached = await _core.SetAdopterAsync(adopter.Id);
            if (attached is null) return;
        }
        CartResponse? added = await _core.AddPetAsync(pet, product, price);
        if (added is null || added.Cancelled || !InCart(pet)) ShowError(L($"{pet.Name} n'a pas été ajouté au panier.", $"{pet.Name} was not added to the cart."));
    });

    private Task ReserveAsync(PetView pet) => RunAsync(async () =>
    {
        if (await CustomerPickerDialog.ShowAsync(Context, L("Client de la réservation", "Reservation customer")) is not { } buyer) return;
        await PetReservationDialog.ShowAsync(Context, pet, buyer.Id, buyer.DisplayName);
        await ReloadAsync();
    });

    private void ShowError(string? message)
    {
        ErrorBanner.IsVisible = message is not null;
        ErrorText.Text = message;
    }

    /// <summary>One gesture at a time; an engine refusal is told in the banner, in the gallery as in the record.</summary>
    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        ShowError(null);
        try
        {
            await action();
        }
        catch (RpcException ex)
        {
            ShowError(Screen.Explain(ex));
        }
        finally
        {
            _busy = false;
            Render();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Cart.Changed -= OnCartChanged;
        base.Dispose(disposing);
    }
}
