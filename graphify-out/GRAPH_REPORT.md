# Graph Report - pub-pet-store  (2026-12-27)

## Corpus Check
- 217 files · ~129,752 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 77 file(s) not represented in the graph (top: .axaml 47, .nupkg 16, (none) 4)
- WARNING: 77 of 298 files seen (26%) have no supported extractor and are missing from this graph entirely. It may look complete while representing only part of the codebase.

## Summary
- 2934 nodes · 9460 edges · 134 communities (83 shown, 51 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 865 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- SaleView
- Fact
- SessionState
- stilldeep_intelligence_contracts_v1
- RentalsPanel
- AdoptionGallery
- Task
- CustomerFilesTab
- StillDeep.Examples.PetStore.Shell.Dialogs
- StillDeep.Examples.PetStore.Screen
- MainShell
- SaleCart
- PostScreenOptions
- Guid
- StillDeep Pet Store
- CustomersView
- StillDeep.Examples.PetStore.Shell.csproj
- Sale
- StillDeepPost
- ChatPanel
- SaleReceipt
- PostScreen
- Lang.T
- HistoryTests
- Ui.RunAsync
- HistoryView
- BookingDialog
- InlineData
- check-extra.py
- PaymentView
- CartLine
- PosDialog.Fail
- PosDialog.L
- Func
- PostWindow
- Member
- RefundCreditOffer
- PostDesign
- ShiftCloseDialog
- CloseShiftDialog
- stilldeep_shared_access
- AgendaView
- FakeLink
- RefundDialog
- IReadOnlyList
- AgendaLayoutTests.The_week_fits_the_screenAsync
- PosView
- AdoptionView
- Product
- Lang
- ShiftOpenView
- PetStoreApp
- Appointment
- DateTime
- RefundDialog.PreviewAsync
- RefundDraft
- RoutedEventArgs
- ChatCore
- CardSale
- PrinterRow
- SessionAccess.CanView
- Lang.L
- LoginView
- SaleView.LoadCatalogAsync
- Adoption
- ReservationCancel
- InteractionChoiceDialog
- ReaderRow
- RefundOfferWatch
- ScanCapture
- AGENTS.md
- AgendaDays.Local
- ChatText
- CustomersView.LoadRelatedAsync
- DevicesView
- MediaImage
- PetPhotos.OfDocumentsAsync
- Event
- QuestionDialog
- AgendaView.LoadAsync
- PosDialog
- HeldCartsDialog
- Lang.TryRead
- AgendaView.Render
- ChatPeer
- StyledProperty
- PaymentDialog
- TileArt
- Money
- MissingExtension
- PosContext
- PetPage
- PauseView
- ChatPanel.RenderConversation
- CustomersView.SearchAsync
- ShiftPickerDialog.LoadAsync
- AdoptionBadge
- PetAvatar
- Cart
- MedalMark
- CustomersCore
- PetReservationDialog.ShowAsync
- ThemeStore
- RentalDeposit.OnLine
- DevicesCore
- DateOnly
- Icon
- PaymentView.ChooseLocationAsync
- Rental
- SearchTurns
- PetStoreApp.WatchPrintsAsync
- SaleWords.Printed
- PaymentCore
- DemoIdentityLoadTests
- PetStore/Store/Program.cs
- ChatProductSearch.FindAsync
- SaleAppointment
- AgendaMode
- PastTab
- Stream
- CustomerTab
- Choice
- .mcp.json
- run.sh

## God Nodes (most connected - your core abstractions)
1. `SaleView` - 147 edges
2. `PostScreen` - 134 edges
3. `CustomersView` - 99 edges
4. `StillDeep.Examples.PetStore.Screen` - 95 edges
5. `MainShell` - 75 edges
6. `SaleCart` - 73 edges
7. `AdoptionGallery` - 71 edges
8. `AgendaView` - 71 edges
9. `StillDeep.Examples.PetStore.Shell.Dialogs` - 62 edges
10. `PostScreenOptions` - 60 edges

## Surprising Connections (you probably didn't know these)
- `6. Before saying it is done` --references--> `FakeLink`  [INFERRED]
  AGENTS.md → Tests/StillDeep.Examples.PetStore.Tests/PostScreenTests.cs
- `What this repository is` --references--> `PostScreen`  [INFERRED]
  AGENTS.md → PetStore/Lib/Screen/PostScreen.cs
- `Communiquer avec le serveur` --references--> `PostScreen`  [INFERRED]
  README.fr.md → PetStore/Lib/Screen/PostScreen.cs
- `Organisation du dépôt` --references--> `PostScreen`  [INFERRED]
  README.fr.md → PetStore/Lib/Screen/PostScreen.cs
- `Repository layout` --references--> `PostScreen`  [INFERRED]
  README.md → PetStore/Lib/Screen/PostScreen.cs

## Import Cycles
- None detected.

## Communities (134 total, 51 thin omitted)

### Community 0 - "SaleView"
Cohesion: 0.05
Nodes (5): Sale, CardSalesPanel, SaleView, Current, SelectedLine

### Community 1 - "Fact"
Cohesion: 0.10
Nodes (3): SaleRepriced, PostScreenTests, SaleCartTests

### Community 2 - "SessionState"
Cohesion: 0.08
Nodes (8): PostChat, WholeCustomerFile, BookingDialogTests, ChangeNoticeTests, ChatReportTests, ChatTests, PosDialogTests, QuantityDialogTests

### Community 3 - "stilldeep_intelligence_contracts_v1"
Cohesion: 0.09
Nodes (6): StillDeep.Examples.PetStore.Shell.Views, StillDeep.Examples.PetStore.Shell.Ui, StillDeep.Examples.PetStore.Tests, StillDeep.Examples.PetStore.Shell.Chat, StillDeep.Examples.PetStore.Shell, ShownTabsTests

### Community 4 - "RentalsPanel"
Cohesion: 0.06
Nodes (15): RentalReturns, Shown, RentalReturnStep, DepositBack, DepositGiven, FeesCharged, FeesPending, HasFees (+7 more)

### Community 5 - "AdoptionGallery"
Cohesion: 0.11
Nodes (3): AdoptionGallery, Today, Waiting

### Community 6 - "Task"
Cohesion: 0.09
Nodes (3): SaleUnits, ItemDetails, SaleCore

### Community 7 - "CustomerFilesTab"
Cohesion: 0.07
Nodes (10): CustomerFileContent, CustomerFiles, ListOrder, Names, CustomerFilesTab, CanAdd, MaxUploadBytes, Selected (+2 more)

### Community 10 - "MainShell"
Cohesion: 0.08
Nodes (9): BadgeNotices, ConfirmDialog, MainShell, Cart, Customers, Lang, Screen, ShowsSale (+1 more)

### Community 11 - "SaleCart"
Cohesion: 0.08
Nodes (14): SaleCart, Ask, AutoFinalize, CartId, Current, HasCart, HasLines, InPayment (+6 more)

### Community 12 - "PostScreenOptions"
Cohesion: 0.11
Nodes (10): PostScreenOptions, Context, Culture, Deliver, DisplayLocale, Fault, PostLabel, StoreName (+2 more)

### Community 13 - "Guid"
Cohesion: 0.11
Nodes (6): PetEditDialog, ChosenSpecies, PetEditCore, PetOption, PetReference, PetRow

### Community 14 - "StillDeep Pet Store"
Cohesion: 0.05
Nodes (38): Run, Simple Pet Store (WinForms), `SimplePetStore.Core`, one file per topic, Where to look, Before you push, Build and run, Command line, Develop (+30 more)

### Community 15 - "CustomersView"
Cohesion: 0.08
Nodes (7): CustomersView, CanEditPets, PickMode, SelectedId, SelectedPet, SelectedReservation, SelectedRow

### Community 16 - "StillDeep.Examples.PetStore.Shell.csproj"
Cohesion: 0.05
Nodes (38): SimplePetStore.Core, net11.0-windows, StillDeep.Intelligence.Client, StillDeep.Plugins.Pets, StillDeep.Pos.Devices.Windows, StillDeep.Pos.Lib, Microsoft.NET.Sdk, SimplePetStore.Forms (+30 more)

### Community 17 - "Sale"
Cohesion: 0.10
Nodes (5): Sale, Ask, Current, InPayment, LastSale

### Community 19 - "StillDeepPost"
Cohesion: 0.07
Nodes (15): StillDeepPost, Adoption, Catalog, Client, Customers, Employees, Format, Grooming (+7 more)

### Community 20 - "ChatPanel"
Cohesion: 0.10
Nodes (7): ChatPanel, Available, IsOpen, Online, Thinking, UnreadTotal, Usable

### Community 21 - "SaleReceipt"
Cohesion: 0.10
Nodes (8): TableHead, Columns, RightColumns, StyleKeyOverride, AdoptionContractWindow, Adopted, SaleReceipt, SaleReceiptCore

### Community 22 - "PostScreen"
Cohesion: 0.07
Nodes (16): PostScreen, Chat, Client, Clock, DisplayLocale, Events, Format, Local (+8 more)

### Community 23 - "Lang.T"
Cohesion: 0.12
Nodes (7): CartPanel, Lang, Culture, English, WorkView, Program, SaleView

### Community 24 - "HistoryTests"
Cohesion: 0.17
Nodes (3): InvoiceSearch, InvoiceSearchResult, HistoryTests

### Community 25 - "Ui.RunAsync"
Cohesion: 0.12
Nodes (4): Ui, BookingDialog, BookedDay, GroomingView

### Community 26 - "HistoryView"
Cohesion: 0.12
Nodes (5): History, HistoryView, InvoiceLine, InvoiceRow, HistoryCore

### Community 27 - "BookingDialog"
Cohesion: 0.11
Nodes (9): CustomerChoice, BookingDialog, ChosenService, NoSlot, PetChoice, ServiceFamilies, ServiceFamily, Grooming (+1 more)

### Community 28 - "InlineData"
Cohesion: 0.10
Nodes (7): LinkNotices, ItemText, DesktopLanguageTests, ItemTextTests, LinkNoticesTests, ServiceFamilyPagingTests, ServiceFamilyTests

### Community 29 - "check-extra.py"
Cohesion: 0.13
Nodes (14): main(), run(), git(), main(), mask(), outgoing(), private_values(), commit_problems() (+6 more)

### Community 30 - "PaymentView"
Cohesion: 0.14
Nodes (5): PaymentView, Active, Current, LineArt, Visible

### Community 31 - "CartLine"
Cohesion: 0.15
Nodes (4): CartAdoptions, CartLineRow, LineId, CartAdoptionTests

### Community 32 - "PosDialog.Fail"
Cohesion: 0.14
Nodes (7): DiscountEntry, Cents, Percent, PercentMillionths, DiscountDialog, Choice, ReasonText

### Community 33 - "PosDialog.L"
Cohesion: 0.15
Nodes (5): CustomerEditDialog, ReasonMissing, FileEditDialog, QuantityDialog, TextPromptDialog

### Community 36 - "PostWindow"
Cohesion: 0.12
Nodes (7): LoginPanel, OpenShiftPanel, ElsewhereId, ResumableHere, PausedPanel, PostWindow, TextDialog

### Community 37 - "Member"
Cohesion: 0.18
Nodes (3): MemberForm, MemberRequests, CustomerRecordTests

### Community 38 - "RefundCreditOffer"
Cohesion: 0.11
Nodes (5): RefundCreditOffer, Credits, RefundCreditTests, English, French

### Community 39 - "PostDesign"
Cohesion: 0.11
Nodes (14): PosTab, PostDesign, Header, Logo, LogoSaysName, Palette, Register, StoreName (+6 more)

### Community 40 - "ShiftCloseDialog"
Cohesion: 0.14
Nodes (3): ShiftCloseDialog, ClosingThisPost, ShiftCloseCore

### Community 41 - "CloseShiftDialog"
Cohesion: 0.13
Nodes (7): ShiftDesk, CanResumeHere, Current, Elsewhere, Paused, SuggestedOpeningCash, CloseShiftDialog

### Community 42 - "stilldeep_shared_access"
Cohesion: 0.20
Nodes (3): SimplePetStore.Core, SimplePetStore.Forms, SimplePetStore.Store

### Community 43 - "AgendaView"
Cohesion: 0.14
Nodes (5): AgendaView, DateCulture, Mode, ModeKey, Walks

### Community 44 - "FakeLink"
Cohesion: 0.13
Nodes (5): FakeLink, Events, Headers, Open, Requests

### Community 45 - "RefundDialog"
Cohesion: 0.13
Nodes (7): RefundDialog, English, Line, MethodCode, MoneyBack, Offer, Reason

### Community 46 - "IReadOnlyList"
Cohesion: 0.12
Nodes (5): Catalog, Customers, Employees, DemoPassword, SignedIn

### Community 48 - "PosView"
Cohesion: 0.11
Nodes (8): PosView, Cart, Context, Lang, Screen, Shell, AdoptionView, RentalsView

### Community 49 - "AdoptionView"
Cohesion: 0.16
Nodes (4): SelectedLine, CustomerDialog, Chosen, AdoptionView

### Community 50 - "Product"
Cohesion: 0.14
Nodes (5): RentalLength, ProductRow, RentalOffer, SaleTile, Chosen

### Community 51 - "Lang"
Cohesion: 0.12
Nodes (6): Lang, Culture, IsEnglish, Names, StatusText, ReservationRow

### Community 55 - "DateTime"
Cohesion: 0.21
Nodes (3): Grooming, AgendaDays, Today

### Community 57 - "RefundDraft"
Cohesion: 0.12
Nodes (8): RefundDraft, Ask, IdempotencyKey, Lines, Options, Sale, RefundPick, RefundChoice

### Community 58 - "RoutedEventArgs"
Cohesion: 0.13
Nodes (6): FooterBar, DialogFooter, Busy, CancelText, ConfirmText, Error

### Community 60 - "CardSale"
Cohesion: 0.16
Nodes (7): CardSale, CardSaleProblem, NeedsCustomer, None, NotAllowed, NotForSale, CardSaleTests

### Community 61 - "PrinterRow"
Cohesion: 0.12
Nodes (15): PrinterRow, EffectiveEndpoint, Endpoint, HasChanged, Label, Mode, Modes, Paper (+7 more)

### Community 62 - "SessionAccess.CanView"
Cohesion: 0.16
Nodes (5): WorkTab, SessionAccess, CanPickCustomer, SessionAccessTests, UndeclaredView

### Community 63 - "Lang.L"
Cohesion: 0.18
Nodes (3): LinkWords, StartupStep, StartupStepTests

### Community 68 - "ReservationCancel"
Cohesion: 0.22
Nodes (6): ReservationCancel, Ask, IdempotencyKey, Preview, ReservationCancelDialog, Reason

### Community 69 - "InteractionChoiceDialog"
Cohesion: 0.22
Nodes (3): InteractionChoiceDialog, ChoiceAnswer, InteractionChoiceCore

### Community 70 - "ReaderRow"
Cohesion: 0.13
Nodes (12): ReaderRow, BaudRate, BaudRates, IsSerial, Kind, Kinds, Label, PortName (+4 more)

### Community 71 - "RefundOfferWatch"
Cohesion: 0.12
Nodes (14): RefundTerms, Asked, Known, Refused, Unknown, RefundOfferWatch, Answered, Credits (+6 more)

### Community 73 - "AGENTS.md"
Cohesion: 0.13
Nodes (14): 1. Know the business before writing code, 2. Build only what StillDeep does, 3. One post per workplace, with its own screens, 4. Design it, then look at it, 5. What the demo gives, and what it does not, 6. Before saying it is done, Build and test, Building software for a business (+6 more)

### Community 74 - "AgendaDays.Local"
Cohesion: 0.20
Nodes (3): BookingCore, BookingForm, Now

### Community 75 - "ChatText"
Cohesion: 0.28
Nodes (4): ChatText, Rich, Source, StyleKeyOverride

### Community 77 - "CustomersView.LoadRelatedAsync"
Cohesion: 0.16
Nodes (4): AppointmentRow, PurchaseRow, RentalRow, CustomerHistory

### Community 79 - "MediaImage"
Cohesion: 0.21
Nodes (6): MediaCore, MediaImage, Client, HasImage, StyleKeyOverride, Url

### Community 80 - "PetPhotos.OfDocumentsAsync"
Cohesion: 0.19
Nodes (3): PetPhotos, TaxNames, FixedTime

### Community 81 - "Event"
Cohesion: 0.22
Nodes (3): StoreItems, Stale, SaleContractTests

### Community 82 - "QuestionDialog"
Cohesion: 0.20
Nodes (8): QuestionDialog, Value, Lancer, Où regarder, Règles que suit cet exemple, Simple Pet Store (WinForms), `SimplePetStore.Core`, un fichier par sujet, Rules this example follows

### Community 84 - "PosDialog"
Cohesion: 0.16
Nodes (8): CustomerPickerDialog, PosDialog, Cart, Context, FirstField, Lang, Screen, IScanWindow

### Community 85 - "HeldCartsDialog"
Cohesion: 0.23
Nodes (3): HeldCartsDialog, SplitDialog, Split

### Community 86 - "Lang.TryRead"
Cohesion: 0.21
Nodes (4): ItemOptionsDialog, Details, TenderDialog, Tender

### Community 88 - "AgendaView.Render"
Cohesion: 0.19
Nodes (3): AgendaDay, NowMarker, TeamMember

### Community 89 - "ChatPeer"
Cohesion: 0.23
Nodes (4): ChatPeer, ContactRow, HasUnread, Unread

### Community 90 - "StyledProperty"
Cohesion: 0.17
Nodes (5): FillWrapPanel, MinItemWidth, GateCard, Subtitle, Title

### Community 94 - "MissingExtension"
Cohesion: 0.21
Nodes (7): MissingExtension, CashRounding, None, NotReceived, PetsOnPost, PetsOnServer, RequiredExtensions

### Community 95 - "PosContext"
Cohesion: 0.30
Nodes (7): PetSheets, PosContext, Cart, Design, Lang, Screen, Shell

### Community 96 - "PetPage"
Cohesion: 0.35
Nodes (4): PetPage, PetPages, PetPagesTests, First

### Community 98 - "ChatPanel.RenderConversation"
Cohesion: 0.25
Nodes (5): Bubble, HasText, HasTime, Reports, ReportRow

### Community 101 - "AdoptionBadge"
Cohesion: 0.18
Nodes (7): AdoptionBadge, Done, Free, Held, Wait, AdoptionCard, AdoptionTrait

### Community 102 - "PetAvatar"
Cohesion: 0.20
Nodes (4): PetAvatar, Initial, PetName, PhotoUrl

### Community 104 - "MedalMark"
Cohesion: 0.25
Nodes (3): MedalMark, Logo, Size

### Community 112 - "Icon"
Cohesion: 0.29
Nodes (3): Icon, Kind, Size

### Community 122 - "ChatProductSearch.FindAsync"
Cohesion: 0.50
Nodes (3): ChatProductSearch, ChatProductsFound, None

### Community 124 - "AgendaMode"
Cohesion: 0.40
Nodes (5): AgendaMode, Day, List, Month, Week

### Community 125 - "PastTab"
Cohesion: 0.40
Nodes (5): PastTab, Appointments, Purchases, Rentals, Reservations

### Community 127 - "CustomerTab"
Cohesion: 0.50
Nodes (4): CustomerTab, Files, History, Pets

## Knowledge Gaps
- **282 isolated node(s):** `SignedIn`, `DemoPassword`, `Current`, `LastSale`, `InPayment` (+277 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 518 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **51 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `PostScreen` connect `PostScreen` to `SaleView`, `Fact`, `SessionState`, `RentalsPanel`, `Task`, `CustomerFilesTab`, `StillDeep.Examples.PetStore.Screen`, `MainShell`, `SaleCart`, `PostScreenOptions`, `Guid`, `StillDeep Pet Store`, `StillDeepPost`, `SaleReceipt`, `HistoryTests`, `HistoryView`, `BookingDialog`, `Func`, `ShiftCloseDialog`, `AgendaLayoutTests.The_week_fits_the_screenAsync`, `PosView`, `Product`, `Lang`, `ShiftOpenView`, `PetStoreApp`, `DateTime`, `RefundDraft`, `ChatCore`, `CardSale`, `LoginView`, `Adoption`, `ReservationCancel`, `InteractionChoiceDialog`, `AGENTS.md`, `AgendaDays.Local`, `MediaImage`, `PetPhotos.OfDocumentsAsync`, `AgendaView.LoadAsync`, `PosDialog`, `TileArt`, `MissingExtension`, `PosContext`, `PauseView`, `ShiftPickerDialog.LoadAsync`, `CustomersCore`, `PetReservationDialog.ShowAsync`, `DevicesCore`, `CancellationToken`, `DateOnly`, `PetStoreApp.WatchPrintsAsync`, `PaymentCore`, `StillDeepPost.DisposeAsync`, `ChatProductSearch.FindAsync`?**
  _High betweenness centrality (0.081) - this node is a cross-community bridge._
- **Are the 3 inferred relationships involving `SaleView` (e.g. with `MainShell.Tabs()` and `AdoptionView.AdoptionView()`) actually correct?**
  _`SaleView` has 3 INFERRED edges - model-reasoned connections that need verification._
- **What connects `SignedIn`, `DemoPassword`, `Current` to the rest of the system?**
  _282 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `SaleView` be split into smaller, more focused modules?**
  _Cohesion score 0.04950495049504951 - nodes in this community are weakly interconnected._
- **Why does `CustomersView` connect `CustomersView` to `AdoptionGallery`, `Task`, `CustomerFilesTab`, `StillDeep.Examples.PetStore.Screen`, `MainShell`, `Guid`, `BookingDialog`, `Func`, `Member`, `PosView`, `Lang`, `RoutedEventArgs`, `CustomersView.RunAsync`, `CustomersView.LoadRelatedAsync`, `PosView.Dispose`, `CustomersView.SearchAsync`, `CustomersCore`, `PastTab`, `CustomerTab`?**
  _High betweenness centrality (0.042) - this node is a cross-community bridge._
- **Should `Fact` be split into smaller, more focused modules?**
  _Cohesion score 0.09899396378269618 - nodes in this community are weakly interconnected._
- **Why does `AdoptionGallery` connect `AdoptionGallery` to `StillDeep.Examples.PetStore.Shell.Dialogs`, `SaleCart`, `Guid`, `PosView`, `CardSale`, `Adoption`, `PetPhotos.OfDocumentsAsync`, `PosView.Dispose`, `PetPage`, `DateOnly`?**
  _High betweenness centrality (0.035) - this node is a cross-community bridge._