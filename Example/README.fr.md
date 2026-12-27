# Simple Pet Store (WinForms)

> [English version](README.md) · [README principal en français](../README.fr.md)

Le plus petit exemple lisible d'un point de vente StillDeep : la caisse de l'animalerie (vente, adoption, toilettage), en
WinForms ordinaire (contrôles standard, sans style, sans composant externe). L'intérêt n'est pas dans les écrans : il est
dans **la façon dont un écran parle à StillDeep**. Les postes complets de ce dépôt sont dans `PetStore/` (Avalonia).

## Où regarder

| Dossier | Contenu |
|---|---|
| `SimplePetStore.Core` | **Tous les appels à StillDeep, et rien d'autre.** Aucune fenêtre, aucune référence à WinForms. Commencez ici. |
| `SimplePetStore.Forms` | Les fenêtres communes aux onglets de la caisse : connexion, ouverture et fermeture du quart, panier, paiement, recherche de client, questions des extensions. Affichage seulement : elles appellent `SimplePetStore.Core`, jamais le contrat. |
| `SimplePetStore.Store` | La caisse : onglet Vente (catalogue), onglet Adoption (animaux) et onglet Toilettage (agenda du salon, réservation, encaissement d'un rendez-vous), un seul panier commun. |

### `SimplePetStore.Core`, un fichier par sujet

| Fichier | Appels du contrat |
|---|---|
| `StillDeepPost.cs` | Démarre la caisse dans ce processus (`StillDeep.Pos.Lib`), ouvre le contrat sur son lien direct, suit la session. |
| `Employees.cs` | `UserService.ListUsersForPost`, `SessionService.SignIn` / `SignOut` |
| `ShiftDesk.cs` | `ShiftService.OpenShift`, `PrepareCloseShift`, `CloseShift`, `PauseShift`, `ResumeShift` |
| `Catalog.cs` | `CatalogService.ListCategories`, `SearchProducts` |
| `Sale.cs` | `SalesService.CreateCart`, `AddItem`, `UpdateQuantity`, `RemoveLine`, `AssociateMember`, `CancelSale`, `BeginPayment`, `SelectPaymentMethod`, `ProcessPayment`, `FinalizeTransaction`, `ReceiptService.EmitReceipt`, et les questions des extensions |
| `Customers.cs` | `MemberService.SearchMembers` |
| `Adoption.cs` | Extension Animaux : `ExtensionService.CallExtension` (`pets.sale_list`), `DocumentService.ListDocuments`, adoption comme ligne du panier |
| `Grooming.cs` | `AppointmentService.ListAppointments`, `UpdateAppointment`, `GetAvailability`, `CreateAppointment`, `SessionClockService.ToUtc` |

## Règles que suit cet exemple

- **Le moteur décide, l'écran montre.** Prix, taxes, totaux, monnaie à rendre, droits, statut permis d'un rendez-vous,
  animal adoptable ou non : tout vient de StillDeep (ou de l'extension Animaux). Un refus revient en `RpcException` ;
  `StillDeepPost.Explain` en donne le texte dans la langue de l'écran, et la fenêtre l'affiche.
- **Chaque fenêtre dit qui peut l'ouvrir.** Chaque vue et chaque boîte déclare sa règle (`[RequiresPermission]`,
  `[SignedInPage]`, `[PublicPage]`), jugée par `Employees.CanView` sur les droits de la session : un onglet auquel l'employé n'a
  pas accès n'est pas construit, et l'écran de travail disparaît à la déconnexion.
- **Un paiement n'est jamais pris deux fois.** Après une réponse perdue, la même demande repart avec la même
  `idempotency_key` : la caisse rend sa première réponse.
- **Un panier par poste.** Fournitures, adoptions et services de toilettage vont dans la même vente et se paient
  ensemble.
- **Une extension peut demander avant d'accepter** (par exemple Animaux : pour quel animal ?). La caisse répond par une
  question (`Interaction`) ; `Sale` la pose par `QuestionDialog` et renvoie le même geste avec la réponse.
- **L'argent est en cents entiers** (`Money.Cents`), les quantités en millièmes d'unité (`Quantity.MilliUnits`). Jamais
  de virgule flottante.

## Lancer

Windows seulement. Un simple clone tourne contre le serveur de démonstration hébergé : `dotnet build` restaure les
paquets StillDeep committés dans `Core/` à la racine, et le poste se connecte avec son identité de démonstration scellée.

```bat
dotnet run --project Example\Store
```

Le `pos.json` à côté de l'exécutable porte `demo_mode: true` ; l'adresse du serveur n'y est pas, elle est dans
`demo-identity.enc`, le même fichier que pour la caisse Avalonia (voir « Communiquer avec le serveur » dans le
[README](../README.fr.md)). Sur une même machine, c'est le même poste que la caisse Avalonia (chaque machine tire son
poste au premier lancement), et un poste ne tourne que dans un
programme à la fois : fermez d'abord la caisse Avalonia. `--lang en` affiche les écrans en anglais. Employés de
démonstration : mot de passe `stilldeep123`.
