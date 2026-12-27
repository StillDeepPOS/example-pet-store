using SimplePetStore.Core;
using SimplePetStore.Forms;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;
using StillDeep.Shared.Access;

namespace SimplePetStore.Store;

/// <summary>The Adoption tab of the register: the animals waiting for a family; an adoption is paid with the supplies, in the same sale.</summary>
[SignedInPage]
internal sealed class AdoptionView : UserControl
{
    private readonly StillDeepPost _post;
    private Transaction? _shownSale;
    private readonly ListView _animals = Ui.List((Lang.T("Nom", "Name"), 160), (Lang.T("Sexe", "Sex"), 70), (Lang.T("Âge", "Age"), 110),
        (Lang.T("Frais", "Fee"), 90), (Lang.T("État", "Status"), 300));

    public AdoptionView(StillDeepPost post)
    {
        _post = post;
        FlowLayoutPanel adoptionBottom = Ui.Row(Ui.Button(Lang.T("Adopter", "Adopt"), OnAdopt), Ui.Button(Lang.T("Actualiser", "Refresh"), OnRefreshAnimals));
        adoptionBottom.Dock = DockStyle.Bottom;
        Controls.Add(_animals);
        Controls.Add(adoptionBottom);
        _animals.DoubleClick += OnAdopt;
        // The list shows « in this sale » as the cart changes.
        post.Sale.Changed += ShowAnimalStates;
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await LoadAnimalsAsync();
    }

    private async void OnRefreshAnimals(object? sender, EventArgs e) => await LoadAnimalsAsync();

    private async Task LoadAnimalsAsync()
        => await Ui.RunAsync(_post, null, async () =>
        {
            IReadOnlyList<PetView> animals = await _post.Adoption.AnimalsAsync();
            _animals.BeginUpdate();
            _animals.Items.Clear();
            foreach (PetView animal in animals.Where(a => !a.IsAdopted))
            {
                string fee = animal.SalePriceCents is { } cents ? _post.Format.Cents(cents) : string.Empty;
                _animals.Items.Add(new ListViewItem([animal.Name, SexText(animal.Sex), _post.Adoption.AgeText(animal), fee, string.Empty]) { Tag = animal });
            }
            _animals.EndUpdate();
            ShowAnimalStates();
        });

    /// <summary>The Status column: what Pets says about each animal right now. A sale just paid reloads the list (adopted animals leave it).</summary>
    private async void ShowAnimalStates()
    {
        if (_post.Sale.LastSale is { } sold && !ReferenceEquals(sold, _shownSale))
        {
            _shownSale = sold;
            await LoadAnimalsAsync();
            return;
        }
        foreach (ListViewItem row in _animals.Items)
        {
            if (row.Tag is PetView animal) row.SubItems[4].Text = StateText(animal);
        }
    }

    /// <summary>The sex code of the Pets record (« male », « female »), in the screen language.</summary>
    private static string SexText(string? code) => code switch
    {
        "male" => Lang.T("Mâle", "Male"),
        "female" => Lang.T("Femelle", "Female"),
        _ => code ?? string.Empty,
    };

    private string StateText(PetView animal)
    {
        if (_post.Adoption.InCart(animal)) return Lang.T("Dans cette vente", "In this sale");
        return _post.Adoption.Block(animal) switch
        {
            PetAdoptionBlock.None => Lang.T("Prêt à adopter", "Ready for adoption"),
            PetAdoptionBlock.HeldBySale => Lang.T("Dans une vente en cours sur un poste", "In a sale in progress on a register"),
            PetAdoptionBlock.NotReady => Lang.T($"Prêt à partir le {animal.ReadyOn:d}", $"Ready to leave on {animal.ReadyOn:d}"),
            PetAdoptionBlock.FeeMissing => Lang.T("Frais d'adoption à renseigner sur la fiche", "Adoption fee missing on the record"),
            PetAdoptionBlock.Adopted => Lang.T("Déjà adopté", "Already adopted"),
            _ => Lang.T("Pas à l'adoption", "Not for adoption"),
        };
    }

    /// <summary>
    /// Adopting needs a customer on the sale (Pets requires one): it is chosen first when the sale has none. Then the animal
    /// goes into the cart; Pets holds it for this sale until the sale is paid or cancelled.
    /// </summary>
    private async void OnAdopt(object? sender, EventArgs e)
    {
        if (Ui.Selected<PetView>(_animals) is not { } animal || _post.Adoption.InCart(animal)) return;
        if (_post.Adoption.Block(animal) != PetAdoptionBlock.None)
        {
            Ui.Info(StateText(animal));
            return;
        }
        if (_post.Sale.Current is not { MemberId.Length: > 0 })
        {
            if (!Ui.Allowed<CustomerDialog>(_post) || CustomerDialog.Choose(FindForm(), _post) is not { } adopter) return;
            if (!await Ui.RunAsync(_post, null, () => _post.Sale.SetCustomerAsync(adopter.MemberId))) return;
        }
        await Ui.RunAsync(_post, sender as Control, () => _post.Adoption.AdoptAsync(animal));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _post.Sale.Changed -= ShowAnimalStates;
        base.Dispose(disposing);
    }
}
