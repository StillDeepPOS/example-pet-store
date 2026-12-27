# Simple Pet Store (WinForms)

> [Version française](README.fr.md) · [Main README](../README.md)

The smallest readable example of a StillDeep point of sale: the pet store's register (sale, adoption, grooming), in plain
WinForms (standard controls, no styling, no external component). The point is not the screens: it is **how a screen
talks to StillDeep**. The full-featured registers of this repository are in `PetStore/` (Avalonia).

## Where to look

| Folder | What it holds |
|---|---|
| `SimplePetStore.Core` | **Every call to StillDeep, and nothing else.** No window, no WinForms reference. Start here. |
| `SimplePetStore.Forms` | The windows shared by the register's tabs: sign in, open/close the shift, cart, payment, customer search, extension questions. Display only: they call `SimplePetStore.Core`, never the contract. |
| `SimplePetStore.Store` | The register: Sale tab (catalog), Adoption tab (animals) and Grooming tab (the salon's agenda, booking, checkout of an appointment), one shared cart. |

### `SimplePetStore.Core`, one file per topic

| File | Contract calls |
|---|---|
| `StillDeepPost.cs` | Starts the register in this process (`StillDeep.Pos.Lib`), opens the contract on its direct link, follows the session. |
| `Employees.cs` | `UserService.ListUsersForPost`, `SessionService.SignIn` / `SignOut` |
| `ShiftDesk.cs` | `ShiftService.OpenShift`, `PrepareCloseShift`, `CloseShift`, `PauseShift`, `ResumeShift` |
| `Catalog.cs` | `CatalogService.ListCategories`, `SearchProducts` |
| `Sale.cs` | `SalesService.CreateCart`, `AddItem`, `UpdateQuantity`, `RemoveLine`, `AssociateMember`, `CancelSale`, `BeginPayment`, `SelectPaymentMethod`, `ProcessPayment`, `FinalizeTransaction`, `ReceiptService.EmitReceipt`, and the questions of extensions |
| `Customers.cs` | `MemberService.SearchMembers` |
| `Adoption.cs` | Pets extension: `ExtensionService.CallExtension` (`pets.sale_list`), `DocumentService.ListDocuments`, adoption as a cart line |
| `Grooming.cs` | `AppointmentService.ListAppointments`, `UpdateAppointment`, `GetAvailability`, `CreateAppointment`, `SessionClockService.ToUtc` |

## Rules this example follows

- **The engine decides, the screen shows.** Prices, taxes, totals, change due, rights, which status an appointment may
  take, whether an animal can be adopted: all come from StillDeep (or from the Pets extension). A refusal comes back as
  an `RpcException`; `StillDeepPost.Explain` gives its text in the screen language, and the window shows it.
- **Each window says who may open it.** Every view and dialog declares its rule (`[RequiresPermission]`, `[SignedInPage]`,
  `[PublicPage]`), judged by `Employees.CanView` on the rights of the session: a tab the employee may not open is not built, and
  the work screen is dropped when they sign out.
- **A payment is never taken twice.** After a lost answer, the same request goes again with the same `idempotency_key`: the
  register returns its first answer.
- **One cart per post.** Supplies, adoptions and grooming services go into the same sale and are paid together.
- **Extensions may ask before they accept** (for example Pets: which pet is this for?). The register answers with a
  question (`Interaction`); `Sale` asks it through `QuestionDialog` and sends the same gesture again with the answer.
- **Money is integer cents** (`Money.Cents`), quantities are thousandths of a unit (`Quantity.MilliUnits`). No floating point.

## Run

Windows only. A plain clone runs against the hosted demo server: the StillDeep packages committed in `Core/` at the root
are restored by `dotnet build`, and the post connects with its sealed demo identity.

```bat
dotnet run --project Example\Store
```

`pos.json` next to the executable holds `demo_mode: true`; the server address is not in it but in `demo-identity.enc`,
the same file as the Avalonia register (see "Talking to the server" in the root `README.md`). On one machine it is the
same post as the Avalonia register (each machine draws its own post on first start), and a post runs in one program
at a time: close the Avalonia register first.
`--lang en` shows the screens in English. Demo employees: password `stilldeep123`.
