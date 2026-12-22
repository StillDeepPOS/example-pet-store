# Graph Report - ps-export2  (2026-12-22)

## Corpus Check
- 211 files · ~125,438 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 80 file(s) not represented in the graph (top: .axaml 47, .nupkg 18, (none) 5)
- WARNING: 80 of 295 files seen (27%) have no supported extractor and are missing from this graph entirely. It may look complete while representing only part of the codebase.

## Summary
- 2871 nodes · 9072 edges · 139 communities (75 shown, 64 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 828 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `0402fd59`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- SaleCart
- ChatPanel
- RoutedEventArgs
- stilldeep_intelligence_contracts_v1
- StillDeepPost
- StillDeep.Examples.PetStore.Shell.Dialogs
- CustomerFilesTab
- RentalsPanel
- CustomersView
- PostScreen
- PostScreenTests.Post
- Guid
- StillDeep.Examples.PetStore.Shell.csproj
- AdoptionGallery
- HistoryView
- Ui.RunAsync
- stilldeep_intelligence_client
- Lang.T
- Lang
- PetStoreApp
- SaleCore
- Sale
- StillDeep.Examples.PetStore.Screen
- Product
- Fact
- check-extra.py
- RequiredExtensionsTests.Post
- PosDialog.Fail
- PosDialog.L
- ShiftCloseDialog
- SaleReceipt
- PostDesign
- MainShell
- SessionState
- InlineData
- Func
- BookingDialog
- AgendaView
- PaymentView
- Member
- TextBox
- ShiftOpenView
- Interaction
- RefundDialog
- ReservationCancel
- LoginView
- StillDeepPost.StillDeepPost
- PosDialog
- CartLine
- HistoryTests
- AgendaTests.Toronto
- RefundDialog.PreviewAsync
- PrinterRow
- CardSale
- RefundCreditOffer
- SessionAccess.CanView
- Adoption
- AgendaView.LoadAsync
- Timestamp
- ReaderRow
- RefundOfferWatch
- ShiftDesk
- ChatText
- CustomersCore
- PosContext
- StillDeep Pet Store
- StillDeep Pet Store
- DesktopLanguageTests
- DevicesView
- Appointment
- MediaImage
- MainShell.Tabs
- CustomersView.SelectPurchaseAsync
- IReadOnlyList
- StoreView
- AdoptionContractWindow
- PetPage
- ScanCapture
- CustomersView.LoadRelatedAsync
- FakeLink
- Cart
- TileArt
- AgendaDays.Local
- RefundCreditTests
- Lang.TryRead
- SaleView.SearchAsync
- PauseView
- AdoptionGallery.FillRows
- Icon
- PostDesignTests.A_salon_opens_on_its_own_screen_with_its_own_tabsAsync
- CustomersView.SearchAsync
- HeldCartsDialog
- RentalReturnStep.Message
- AdoptionBadge
- PetAvatar
- PaymentView.ChooseLocationAsync
- RefundDialog.TryPicks
- MainShell.L
- ShiftPickerDialog.LoadAsync
- MainShell.MainShell
- CustomersView.ShowPast
- README.md
- MedalMark
- ThemeStore
- DevicesCore
- AGENTS.md
- StyledProperty
- RentalDeposit.OnLine
- Building software for a business
- Stream
- PetReservationDialog.ShowAsync
- PosView
- MainShell.OnNoticeAsync
- RentalReturnDialog
- AgendaView.Render
- TableHead
- ItemOptionsDialog
- SaleAppointment
- AgendaMode
- ReservationRow
- Choice
- .mcp.json
- run.sh

## God Nodes (most connected - your core abstractions)
1. `SaleView` - 145 edges
2. `PostScreen` - 134 edges
3. `CustomersView` - 99 edges
4. `StillDeep.Examples.PetStore.Screen` - 91 edges
5. `MainShell` - 75 edges
6. `AdoptionGallery` - 71 edges
7. `AgendaView` - 71 edges
8. `SaleCart` - 70 edges
9. `StillDeep.Examples.PetStore.Shell.Dialogs` - 59 edges
10. `StillDeepPost` - 57 edges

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

## Communities (139 total, 64 thin omitted)

### Community 0 - "SaleCart"
Cohesion: 0.05
Nodes (18): InvoiceSearchResult, SaleCart, Ask, AutoFinalize, CartId, Current, HasCart, HasLines (+10 more)

### Community 1 - "ChatPanel"
Cohesion: 0.05
Nodes (15): ChatPeer, Bubble, HasText, HasTime, ChatPanel, IsOpen, Online, Thinking (+7 more)

### Community 2 - "RoutedEventArgs"
Cohesion: 0.07
Nodes (5): CartLineRow, LineId, SaleView, Current, SelectedLine

### Community 3 - "stilldeep_intelligence_contracts_v1"
Cohesion: 0.10
Nodes (6): StillDeep.Examples.PetStore.Shell.Views, StillDeep.Examples.PetStore.Shell.Ui, StillDeep.Examples.PetStore.Tests, StillDeep.Examples.PetStore.Shell.Chat, StillDeep.Examples.PetStore.Shell, ItemDetails

### Community 4 - "StillDeepPost"
Cohesion: 0.05
Nodes (17): StillDeepPost, Adoption, Catalog, Client, Customers, Employees, Format, Grooming (+9 more)

### Community 7 - "CustomerFilesTab"
Cohesion: 0.07
Nodes (9): CustomerFiles, ListOrder, Names, CustomerFilesTab, CanAdd, MaxUploadBytes, Selected, FileRow (+1 more)

### Community 8 - "RentalsPanel"
Cohesion: 0.08
Nodes (14): RentalReturns, Shown, RentalReturnStep, DepositBack, DepositGiven, FeesCharged, FeesPending, HasFees (+6 more)

### Community 9 - "CustomersView"
Cohesion: 0.08
Nodes (8): CustomersView, CanEditPets, PickMode, SelectedId, SelectedPet, SelectedReservation, SelectedRow, PetRow

### Community 10 - "PostScreen"
Cohesion: 0.06
Nodes (20): ChatProductSearch, ChatProductsFound, None, InvoiceSearch, PostScreen, Chat, Client, Clock (+12 more)

### Community 11 - "PostScreenTests.Post"
Cohesion: 0.10
Nodes (10): CustomerFileContent, PostScreenOptions, Context, Culture, Deliver, DisplayLocale, Fault, PostLabel (+2 more)

### Community 12 - "Guid"
Cohesion: 0.12
Nodes (6): PetChoice, BookingForm, PetEditDialog, ChosenSpecies, PetOption, PetReference

### Community 13 - "StillDeep.Examples.PetStore.Shell.csproj"
Cohesion: 0.05
Nodes (38): SimplePetStore.Core, net11.0-windows, StillDeep.Intelligence.Client, StillDeep.Plugins.Pets, StillDeep.Pos.Devices.Windows, StillDeep.Pos.Lib, Microsoft.NET.Sdk, SimplePetStore.Forms (+30 more)

### Community 14 - "AdoptionGallery"
Cohesion: 0.14
Nodes (3): AdoptionGallery, Today, Waiting

### Community 15 - "HistoryView"
Cohesion: 0.10
Nodes (10): RefundDraft, Ask, IdempotencyKey, Lines, Options, Sale, HistoryView, InvoiceLine (+2 more)

### Community 16 - "Ui.RunAsync"
Cohesion: 0.10
Nodes (7): SelectedLine, LoginPanel, PausedPanel, Ui, BookingDialog, BookedDay, GroomingView

### Community 17 - "stilldeep_intelligence_client"
Cohesion: 0.10
Nodes (4): SimplePetStore.Core, SimplePetStore.Forms, SimplePetStore.Store, Program

### Community 18 - "Lang.T"
Cohesion: 0.10
Nodes (5): CartPanel, CloseShiftDialog, Lang, Culture, English

### Community 20 - "Lang"
Cohesion: 0.09
Nodes (10): Lang, Culture, IsEnglish, Names, LinkWords, StartupStep, StatusText, StoreItems (+2 more)

### Community 21 - "PetStoreApp"
Cohesion: 0.10
Nodes (9): MissingExtension, CashRounding, None, NotReceived, PetsOnPost, PetsOnServer, PetStoreApp, PrintWindow (+1 more)

### Community 22 - "SaleCore"
Cohesion: 0.07
Nodes (3): PetNames, Today, SaleCore

### Community 23 - "Sale"
Cohesion: 0.10
Nodes (5): Sale, Ask, Current, InPayment, LastSale

### Community 25 - "Product"
Cohesion: 0.12
Nodes (5): CounterItems, ServiceFamilies, SaleTile, Chosen, CounterTabsTests

### Community 26 - "Fact"
Cohesion: 0.10
Nodes (8): CardSaleProblem, NeedsCustomer, None, NotAllowed, NotForSale, CardSaleTests, DemoIdentityLoadTests, SaleContractTests

### Community 27 - "check-extra.py"
Cohesion: 0.13
Nodes (14): main(), run(), git(), main(), mask(), outgoing(), private_values(), commit_problems() (+6 more)

### Community 28 - "RequiredExtensionsTests.Post"
Cohesion: 0.16
Nodes (3): RequiredExtensions, CustomerHistoryTests, RequiredExtensionsTests

### Community 29 - "PosDialog.Fail"
Cohesion: 0.13
Nodes (7): DiscountEntry, Cents, Percent, PercentMillionths, DiscountDialog, Choice, ReasonText

### Community 30 - "PosDialog.L"
Cohesion: 0.15
Nodes (4): BookingCore, ReasonMissing, FileEditDialog, TextPromptDialog

### Community 31 - "ShiftCloseDialog"
Cohesion: 0.14
Nodes (3): ShiftCloseDialog, ClosingThisPost, ShiftCloseCore

### Community 32 - "SaleReceipt"
Cohesion: 0.13
Nodes (4): SaleWords, SaleReceipt, SaleReceiptCore, NoPrinterWordsTests

### Community 33 - "PostDesign"
Cohesion: 0.08
Nodes (15): StillDeep.Examples.PetStore.Store, PostDesign, Header, Logo, LogoSaysName, Palette, Register, StoreName (+7 more)

### Community 34 - "MainShell"
Cohesion: 0.13
Nodes (8): MainShell, Cart, Customers, History, Lang, Sale, Screen, ShowsSale

### Community 35 - "SessionState"
Cohesion: 0.25
Nodes (4): PostChat, WholeCustomerFile, Available, ChatTests

### Community 36 - "InlineData"
Cohesion: 0.12
Nodes (5): LinkNotices, ItemText, ItemTextTests, LinkNoticesTests, ServiceFamilyPagingTests

### Community 38 - "BookingDialog"
Cohesion: 0.13
Nodes (8): CustomerChoice, BookingDialog, ChosenService, NoSlot, ServiceFamily, Grooming, Walks, ServiceFamilyTests

### Community 39 - "AgendaView"
Cohesion: 0.13
Nodes (5): AgendaView, DateCulture, Mode, ModeKey, Walks

### Community 40 - "PaymentView"
Cohesion: 0.17
Nodes (5): PaymentView, Active, Current, LineArt, Visible

### Community 41 - "Member"
Cohesion: 0.19
Nodes (4): MemberForm, MemberRequests, CustomerEditDialog, CustomerRecordTests

### Community 42 - "TextBox"
Cohesion: 0.11
Nodes (12): CustomerDialog, Chosen, PaymentDialog, QuestionDialog, Value, TextDialog, Règles que suit cet exemple, Rules this example follows (+4 more)

### Community 44 - "Interaction"
Cohesion: 0.17
Nodes (3): InteractionChoiceDialog, ChoiceAnswer, InteractionChoiceCore

### Community 45 - "RefundDialog"
Cohesion: 0.13
Nodes (7): RefundDialog, English, Line, MethodCode, MoneyBack, Offer, Reason

### Community 46 - "ReservationCancel"
Cohesion: 0.18
Nodes (6): ReservationCancel, Ask, IdempotencyKey, Preview, ReservationCancelDialog, Reason

### Community 48 - "StillDeepPost.StillDeepPost"
Cohesion: 0.11
Nodes (5): Catalog, Customers, Employees, DemoPassword, SignedIn

### Community 49 - "PosDialog"
Cohesion: 0.10
Nodes (14): CustomerPickerDialog, PosDialog, Cart, Context, FirstField, FooterBar, Lang, Screen (+6 more)

### Community 54 - "PrinterRow"
Cohesion: 0.12
Nodes (15): PrinterRow, EffectiveEndpoint, Endpoint, HasChanged, Label, Mode, Modes, Paper (+7 more)

### Community 55 - "CardSale"
Cohesion: 0.16
Nodes (3): CardSale, TaxNames, CardSalesPanel

### Community 57 - "SessionAccess.CanView"
Cohesion: 0.17
Nodes (5): PosTab, SessionAccess, CanPickCustomer, SessionAccessTests, UndeclaredView

### Community 61 - "ReaderRow"
Cohesion: 0.13
Nodes (12): ReaderRow, BaudRate, BaudRates, IsSerial, Kind, Kinds, Label, PortName (+4 more)

### Community 62 - "RefundOfferWatch"
Cohesion: 0.12
Nodes (14): RefundTerms, Asked, Known, Refused, Unknown, RefundOfferWatch, Answered, Credits (+6 more)

### Community 63 - "ShiftDesk"
Cohesion: 0.13
Nodes (9): ShiftDesk, CanResumeHere, Current, Elsewhere, Paused, SuggestedOpeningCash, OpenShiftPanel, ElsewhereId (+1 more)

### Community 64 - "ChatText"
Cohesion: 0.25
Nodes (5): ChatText, Rich, Source, StyleKeyOverride, ShownTabsTests

### Community 66 - "PosContext"
Cohesion: 0.22
Nodes (8): PetEditCore, PetSheets, PosContext, Cart, Design, Lang, Screen, Shell

### Community 67 - "StillDeep Pet Store"
Cohesion: 0.12
Nodes (16): Before you push, Build and run, Command line, Develop, Documentation and AI agents, License, Make it yours, Network (+8 more)

### Community 68 - "StillDeep Pet Store"
Cohesion: 0.12
Nodes (16): Avant de pousser, Communiquer avec le serveur, Compiler et lancer, Documentation et agents IA, Développer, En ligne de commande, En un clic, Exemple simple (WinForms, Windows) (+8 more)

### Community 70 - "DesktopLanguageTests"
Cohesion: 0.15
Nodes (3): RentalLength, RentalOffer, DesktopLanguageTests

### Community 73 - "MediaImage"
Cohesion: 0.21
Nodes (6): MediaCore, MediaImage, Client, HasImage, StyleKeyOverride, Url

### Community 75 - "CustomersView.SelectPurchaseAsync"
Cohesion: 0.14
Nodes (5): CustomerTab, Files, History, Pets, PurchaseRow

### Community 81 - "PetPage"
Cohesion: 0.32
Nodes (4): PetPage, PetPages, PetPagesTests, First

### Community 84 - "CustomersView.LoadRelatedAsync"
Cohesion: 0.19
Nodes (3): AppointmentRow, RentalRow, CustomerHistory

### Community 85 - "FakeLink"
Cohesion: 0.17
Nodes (5): FakeLink, Events, Headers, Open, Requests

### Community 88 - "AgendaDays.Local"
Cohesion: 0.20
Nodes (3): AgendaDay, Now, NowMarker

### Community 89 - "RefundCreditTests"
Cohesion: 0.24
Nodes (3): RefundCreditTests, English, French

### Community 90 - "Lang.TryRead"
Cohesion: 0.21
Nodes (4): QuantityDialog, TenderDialog, Tender, TipDialog

### Community 94 - "Icon"
Cohesion: 0.20
Nodes (3): Icon, Kind, Size

### Community 98 - "HeldCartsDialog"
Cohesion: 0.31
Nodes (3): HeldCartsDialog, SplitDialog, Split

### Community 100 - "AdoptionBadge"
Cohesion: 0.18
Nodes (7): AdoptionBadge, Done, Free, Held, Wait, AdoptionCard, AdoptionTrait

### Community 102 - "PetAvatar"
Cohesion: 0.20
Nodes (4): PetAvatar, Initial, PetName, PhotoUrl

### Community 109 - "CustomersView.ShowPast"
Cohesion: 0.20
Nodes (5): PastTab, Appointments, Purchases, Rentals, Reservations

### Community 110 - "README.md"
Cohesion: 0.31
Nodes (4): Lancer, Où regarder, Simple Pet Store (WinForms), `SimplePetStore.Core`, un fichier par sujet

### Community 112 - "MedalMark"
Cohesion: 0.25
Nodes (3): MedalMark, Logo, Size

### Community 115 - "AGENTS.md"
Cohesion: 0.25
Nodes (7): Build and test, Documentation for agents, Documentation MCP server, Rules, Talking to the server, Usage terms, What this repository is

### Community 117 - "StyledProperty"
Cohesion: 0.25
Nodes (5): FillWrapPanel, MinItemWidth, GateCard, Subtitle, Title

### Community 119 - "Building software for a business"
Cohesion: 0.29
Nodes (7): 1. Know the business before writing code, 2. Build only what StillDeep does, 3. One post per workplace, with its own screens, 4. Design it, then look at it, 5. What the demo gives, and what it does not, 6. Before saying it is done, Building software for a business

### Community 122 - "PosView"
Cohesion: 0.29
Nodes (6): PosView, Cart, Context, Lang, Screen, Shell

### Community 126 - "TableHead"
Cohesion: 0.33
Nodes (4): TableHead, Columns, RightColumns, StyleKeyOverride

### Community 130 - "AgendaMode"
Cohesion: 0.40
Nodes (5): AgendaMode, Day, List, Month, Week

## Knowledge Gaps
- **281 isolated node(s):** `SignedIn`, `DemoPassword`, `Current`, `LastSale`, `InPayment` (+276 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 512 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **64 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `PostScreen` connect `PostScreen` to `SaleCart`, `ChatPanel`, `StillDeepPost`, `Task`, `CustomerFilesTab`, `RentalsPanel`, `PostScreenTests.Post`, `Guid`, `HistoryView`, `PetStoreApp`, `SaleCore`, `StillDeep.Examples.PetStore.Screen`, `Product`, `Fact`, `RequiredExtensionsTests.Post`, `PosDialog.L`, `ShiftCloseDialog`, `SaleReceipt`, `MainShell`, `SessionState`, `Func`, `ShiftOpenView`, `Interaction`, `ReservationCancel`, `LoginView`, `PosDialog`, `HistoryTests`, `AgendaTests.Toronto`, `CardSale`, `Adoption`, `AgendaView.LoadAsync`, `Timestamp`, `CustomersCore`, `PosContext`, `StillDeep Pet Store`, `StillDeep Pet Store`, `MediaImage`, `FakeLink`, `TileArt`, `AgendaDays.Local`, `RefundCreditTests`, `PauseView`, `AdoptionGallery.FillRows`, `PostDesignTests.A_salon_opens_on_its_own_screen_with_its_own_tabsAsync`, `ShiftPickerDialog.LoadAsync`, `MainShell.MainShell`, `DevicesCore`, `AGENTS.md`, `PetReservationDialog.ShowAsync`, `PosView`, `StillDeepPost.DisposeAsync`?**
  _High betweenness centrality (0.072) - this node is a cross-community bridge._
- **Are the 3 inferred relationships involving `SaleView` (e.g. with `MainShell.Tabs()` and `AdoptionView.AdoptionView()`) actually correct?**
  _`SaleView` has 3 INFERRED edges - model-reasoned connections that need verification._
- **What connects `SignedIn`, `DemoPassword`, `Current` to the rest of the system?**
  _281 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `SaleCart` be split into smaller, more focused modules?**
  _Cohesion score 0.05036630036630037 - nodes in this community are weakly interconnected._
- **Why does `CustomersView` connect `CustomersView` to `ChatPanel`, `Task`, `StillDeep.Examples.PetStore.Shell.Dialogs`, `CustomerFilesTab`, `Guid`, `MainShell`, `Func`, `BookingDialog`, `Member`, `ReservationCancel`, `Timestamp`, `CustomersCore`, `MainShell.Tabs`, `CustomersView.SelectPurchaseAsync`, `PosView.Dispose`, `CustomersView.LoadRelatedAsync`, `CustomersView.SearchAsync`, `CustomersView.ShowProfile`, `CustomersView.ShowPast`, `PosView`, `ReservationRow`?**
  _High betweenness centrality (0.043) - this node is a cross-community bridge._
- **Should `ChatPanel` be split into smaller, more focused modules?**
  _Cohesion score 0.05045045045045045 - nodes in this community are weakly interconnected._
- **Why does `AgendaView` connect `AgendaView` to `Task`, `StillDeep.Examples.PetStore.Shell.Dialogs`, `Guid`, `Func`, `BookingDialog`, `RefundDialog`, `HistoryTests`, `CardSale`, `AgendaView.LoadAsync`, `Timestamp`, `Appointment`, `MainShell.Tabs`, `IReadOnlyList`, `PosView.Dispose`, `AgendaDays.Local`, `PostDesignTests.A_salon_opens_on_its_own_screen_with_its_own_tabsAsync`, `PosView`, `AgendaView.Render`, `AgendaMode`?**
  _High betweenness centrality (0.038) - this node is a cross-community bridge._