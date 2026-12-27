# Graph Report - example-pet-store  (2026-12-27)

## Corpus Check
- 214 files · ~128,019 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 77 file(s) not represented in the graph (top: .axaml 47, .nupkg 16, (none) 4)
- WARNING: 77 of 295 files seen (26%) have no supported extractor and are missing from this graph entirely. It may look complete while representing only part of the codebase.

## Summary
- 2913 nodes · 9295 edges · 145 communities (78 shown, 67 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 852 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- SaleView
- StillDeep.Examples.PetStore.Shell.Dialogs
- stilldeep_intelligence_contracts_v1
- RentalsPanel
- Task
- CustomerFilesTab
- RoutedEventArgs
- PostScreenTests.Post
- StillDeep.Examples.PetStore.Screen
- SaleCart
- SaleCartTests.OpenAsync
- Lang.T
- StillDeep.Examples.PetStore.Shell.csproj
- Sale
- BookingDialog
- RefundDraft
- Lang
- StillDeepPost
- SaleReceipt
- PosDialog
- Fact
- Guid
- PostScreen
- InlineData
- Ui.RunAsync
- ShiftDesk
- MainShell
- HistoryView
- check-extra.py
- BookingDialog
- AgendaView
- Func
- CartLine
- ShiftCloseDialog
- PosDialog.Fail
- PostWindow
- SaleView.LoadCatalogAsync
- SessionState
- AdoptionGallery
- PaymentView
- ChatPanel
- stilldeep_shared_access
- SaleView.SellCardAsync
- RefundDialog
- Member
- DateTime
- ShiftOpenView
- LoginView
- PosView
- PetStoreApp
- PosDialog.L
- Appointment
- PosContext
- MainShell.Tabs
- RefundCreditOffer
- PrinterRow
- Adoption
- AgendaTests.Toronto
- RefundDialog.PreviewAsync
- DialogFooter
- PostDesign
- AgendaLayoutTests.The_week_fits_the_screenAsync
- IReadOnlyList
- AdoptionView
- InteractionChoiceDialog
- ReaderRow
- RefundOfferWatch
- PetReference
- ChatText
- ScanCapture
- StillDeep Pet Store
- StillDeep Pet Store
- MediaImage
- ChatCore
- ChatPanel.Render
- DevicesView
- ReservationCancel
- SaleView.SearchAsync
- AgendaView.Render
- SelectionChangedEventArgs
- SessionAccess.CanView
- PetPage
- FakeLink
- ChatReportTests.A_shared_report_is_a_button_that_asks_the_server_where_it_opensAsync
- TileArt
- AgendaView.LoadAsync
- MissingExtension
- ShiftPickerDialog.LoadAsync
- PauseView
- ChatPanel.RenderConversation
- PetPhotos.Url
- Money
- StartupStep.Of
- AdoptionBadge
- Cart
- MedalMark
- MainShell.L
- DevicesCore
- README.md
- PetAvatar
- PetReservationDialog.ShowAsync
- PetStoreApp.WatchPrintsAsync
- ThemeStore
- AGENTS.md
- ChatPeer
- DemoIdentityLoadTests
- PetPhotos.OfDocumentsAsync
- RefundCreditTests
- RefundDialog.TryPicks
- ChatPanel.LookUpProductAsync
- PaymentView.ChooseLocationAsync
- Rental
- RentalDeposit.OnLine
- Building software for a business
- Stream
- Icon
- FillWrapPanel
- SplitDialog.ConfirmAsync
- PetNames
- ServiceFamily
- StyledProperty
- CardSaleProblem
- CustomerEditDialog
- ItemOptionsDialog
- SaleAppointment
- TenderDialog
- BadgeNotices.cs
- Choice
- .mcp.json
- run.sh

## God Nodes (most connected - your core abstractions)
1. `SaleView` - 145 edges
2. `PostScreen` - 134 edges
3. `CustomersView` - 99 edges
4. `StillDeep.Examples.PetStore.Screen` - 92 edges
5. `MainShell` - 75 edges
6. `SaleCart` - 73 edges
7. `AdoptionGallery` - 71 edges
8. `AgendaView` - 71 edges
9. `StillDeepPost` - 59 edges
10. `StillDeep.Examples.PetStore.Shell.Dialogs` - 59 edges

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

## Communities (145 total, 67 thin omitted)

### Community 0 - "SaleView"
Cohesion: 0.06
Nodes (7): StoreItems, Stale, SaleTile, Chosen, SaleView, Current, SelectedLine

### Community 2 - "stilldeep_intelligence_contracts_v1"
Cohesion: 0.10
Nodes (5): StillDeep.Examples.PetStore.Shell.Views, StillDeep.Examples.PetStore.Shell.Ui, StillDeep.Examples.PetStore.Tests, StillDeep.Examples.PetStore.Shell.Chat, StillDeep.Examples.PetStore.Shell

### Community 3 - "RentalsPanel"
Cohesion: 0.06
Nodes (15): RentalReturns, Shown, RentalReturnStep, DepositBack, DepositGiven, FeesCharged, FeesPending, HasFees (+7 more)

### Community 4 - "Task"
Cohesion: 0.08
Nodes (3): SaleUnits, PaymentCore, SaleCore

### Community 5 - "CustomerFilesTab"
Cohesion: 0.06
Nodes (10): CustomerFileContent, CustomerFiles, ListOrder, Names, CustomerFilesTab, CanAdd, MaxUploadBytes, Selected (+2 more)

### Community 6 - "RoutedEventArgs"
Cohesion: 0.09
Nodes (7): CustomersView, CanEditPets, PickMode, SelectedId, SelectedPet, SelectedReservation, SelectedRow

### Community 7 - "PostScreenTests.Post"
Cohesion: 0.10
Nodes (10): PostScreenOptions, Context, Culture, Deliver, DisplayLocale, Fault, PostLabel, StoreName (+2 more)

### Community 9 - "SaleCart"
Cohesion: 0.08
Nodes (14): SaleCart, Ask, AutoFinalize, CartId, Current, HasCart, HasLines, InPayment (+6 more)

### Community 11 - "Lang.T"
Cohesion: 0.10
Nodes (7): CartPanel, CloseShiftDialog, Lang, Culture, English, WorkView, SaleView

### Community 12 - "StillDeep.Examples.PetStore.Shell.csproj"
Cohesion: 0.05
Nodes (38): SimplePetStore.Core, net11.0-windows, StillDeep.Intelligence.Client, StillDeep.Plugins.Pets, StillDeep.Pos.Devices.Windows, StillDeep.Pos.Lib, Microsoft.NET.Sdk, SimplePetStore.Forms (+30 more)

### Community 13 - "Sale"
Cohesion: 0.09
Nodes (5): Sale, Ask, Current, InPayment, LastSale

### Community 14 - "BookingDialog"
Cohesion: 0.09
Nodes (7): CustomerChoice, BookingDialog, ChosenService, NoSlot, PetChoice, BookingCore, BookingForm

### Community 15 - "RefundDraft"
Cohesion: 0.14
Nodes (7): RefundDraft, Ask, IdempotencyKey, Lines, Options, Sale, HistoryTests

### Community 16 - "Lang"
Cohesion: 0.09
Nodes (8): Lang, Culture, IsEnglish, Names, LinkWords, SaleWords, StatusText, NoPrinterWordsTests

### Community 17 - "StillDeepPost"
Cohesion: 0.07
Nodes (15): StillDeepPost, Adoption, Catalog, Client, Customers, Employees, Format, Grooming (+7 more)

### Community 18 - "SaleReceipt"
Cohesion: 0.10
Nodes (8): TableHead, Columns, RightColumns, StyleKeyOverride, AdoptionContractWindow, Adopted, SaleReceipt, SaleReceiptCore

### Community 19 - "PosDialog"
Cohesion: 0.09
Nodes (12): FileEditDialog, HeldCartsDialog, PosDialog, Cart, Context, FirstField, Lang, Screen (+4 more)

### Community 20 - "Fact"
Cohesion: 0.15
Nodes (3): CustomerHistoryTests, RequiredExtensionsTests, SaleContractTests

### Community 21 - "Guid"
Cohesion: 0.08
Nodes (6): AppointmentRow, PetRow, PurchaseRow, RentalRow, ReservationRow, CustomersCore

### Community 22 - "PostScreen"
Cohesion: 0.08
Nodes (15): PostScreen, Chat, Client, Clock, DisplayLocale, Events, Format, Local (+7 more)

### Community 23 - "InlineData"
Cohesion: 0.10
Nodes (6): LinkNotices, ItemText, DesktopLanguageTests, ItemTextTests, LinkNoticesTests, ServiceFamilyPagingTests

### Community 24 - "Ui.RunAsync"
Cohesion: 0.12
Nodes (3): SelectedLine, Ui, GroomingView

### Community 25 - "ShiftDesk"
Cohesion: 0.07
Nodes (17): Catalog, Customers, Employees, DemoPassword, SignedIn, ShiftDesk, CanResumeHere, Current (+9 more)

### Community 26 - "MainShell"
Cohesion: 0.09
Nodes (9): MainShell, Cart, Customers, Lang, Sale, Screen, ShowsSale, ShellCore (+1 more)

### Community 27 - "HistoryView"
Cohesion: 0.12
Nodes (5): History, HistoryView, InvoiceLine, InvoiceRow, HistoryCore

### Community 28 - "check-extra.py"
Cohesion: 0.13
Nodes (14): main(), run(), git(), main(), mask(), outgoing(), private_values(), commit_problems() (+6 more)

### Community 29 - "BookingDialog"
Cohesion: 0.09
Nodes (7): PaymentDialog, PrintPreviewWindow, QuestionDialog, Value, TextDialog, BookingDialog, BookedDay

### Community 30 - "AgendaView"
Cohesion: 0.10
Nodes (12): AgendaView, AgendaMode, Day, List, Month, Week, DateCulture, Mode (+4 more)

### Community 31 - "Func"
Cohesion: 0.15
Nodes (3): WorkTab, BadgeWait, ScanWait

### Community 32 - "CartLine"
Cohesion: 0.15
Nodes (4): CartAdoptions, CartLineRow, LineId, CartAdoptionTests

### Community 33 - "ShiftCloseDialog"
Cohesion: 0.14
Nodes (3): ShiftCloseDialog, ClosingThisPost, ShiftCloseCore

### Community 34 - "PosDialog.Fail"
Cohesion: 0.13
Nodes (8): DiscountEntry, Cents, Percent, PercentMillionths, DiscountDialog, Choice, ReasonMissing, ReasonText

### Community 35 - "PostWindow"
Cohesion: 0.11
Nodes (6): LoginPanel, OpenShiftPanel, ElsewhereId, ResumableHere, PausedPanel, PostWindow

### Community 36 - "SaleView.LoadCatalogAsync"
Cohesion: 0.12
Nodes (4): RentalLength, CounterItems, RentalOffer, CounterTabsTests

### Community 37 - "SessionState"
Cohesion: 0.23
Nodes (3): PostChat, WholeCustomerFile, ChatTests

### Community 38 - "AdoptionGallery"
Cohesion: 0.22
Nodes (3): AdoptionGallery, Today, Waiting

### Community 39 - "PaymentView"
Cohesion: 0.17
Nodes (5): PaymentView, Active, Current, LineArt, Visible

### Community 41 - "ChatPanel"
Cohesion: 0.12
Nodes (7): ChatPanel, Available, IsOpen, Online, Thinking, UnreadTotal, Usable

### Community 42 - "stilldeep_shared_access"
Cohesion: 0.20
Nodes (4): SimplePetStore.Core, SimplePetStore.Forms, SimplePetStore.Store, Program

### Community 43 - "SaleView.SellCardAsync"
Cohesion: 0.17
Nodes (3): CardSale, CardSalesPanel, CardSaleTests

### Community 44 - "RefundDialog"
Cohesion: 0.13
Nodes (7): RefundDialog, English, Line, MethodCode, MoneyBack, Offer, Reason

### Community 45 - "Member"
Cohesion: 0.20
Nodes (3): MemberForm, MemberRequests, CustomerRecordTests

### Community 49 - "PosView"
Cohesion: 0.13
Nodes (6): PosView, Cart, Context, Lang, Screen, Shell

### Community 51 - "PosDialog.L"
Cohesion: 0.19
Nodes (3): PetEditDialog, ChosenSpecies, PetEditCore

### Community 53 - "PosContext"
Cohesion: 0.18
Nodes (9): CustomerPickerDialog, PetSheets, ItemDetails, PosContext, Cart, Design, Lang, Screen (+1 more)

### Community 57 - "PrinterRow"
Cohesion: 0.12
Nodes (15): PrinterRow, EffectiveEndpoint, Endpoint, HasChanged, Label, Mode, Modes, Paper (+7 more)

### Community 61 - "DialogFooter"
Cohesion: 0.10
Nodes (15): FooterBar, DialogFooter, Busy, CancelText, ConfirmText, Error, CustomerTab, Files (+7 more)

### Community 62 - "PostDesign"
Cohesion: 0.14
Nodes (13): PosTab, PostDesign, Header, Logo, LogoSaysName, Palette, Register, StoreName (+5 more)

### Community 63 - "AgendaLayoutTests.The_week_fits_the_screenAsync"
Cohesion: 0.14
Nodes (4): StillDeep.Examples.PetStore.Store, Program, AgendaLayoutTests, Headless

### Community 64 - "IReadOnlyList"
Cohesion: 0.15
Nodes (6): ChatProductSearch, ChatProductsFound, None, InvoiceSearch, InvoiceSearchResult, CustomerHistory

### Community 65 - "AdoptionView"
Cohesion: 0.21
Nodes (3): CustomerDialog, Chosen, AdoptionView

### Community 66 - "InteractionChoiceDialog"
Cohesion: 0.22
Nodes (3): InteractionChoiceDialog, ChoiceAnswer, InteractionChoiceCore

### Community 67 - "ReaderRow"
Cohesion: 0.13
Nodes (12): ReaderRow, BaudRate, BaudRates, IsSerial, Kind, Kinds, Label, PortName (+4 more)

### Community 68 - "RefundOfferWatch"
Cohesion: 0.12
Nodes (14): RefundTerms, Asked, Known, Refused, Unknown, RefundOfferWatch, Answered, Credits (+6 more)

### Community 70 - "ChatText"
Cohesion: 0.25
Nodes (5): ChatText, Rich, Source, StyleKeyOverride, ShownTabsTests

### Community 72 - "StillDeep Pet Store"
Cohesion: 0.12
Nodes (16): Before you push, Build and run, Command line, Develop, Documentation and AI agents, License, Make it yours, Network (+8 more)

### Community 73 - "StillDeep Pet Store"
Cohesion: 0.12
Nodes (16): Avant de pousser, Communiquer avec le serveur, Compiler et lancer, Documentation et agents IA, Développer, En ligne de commande, En un clic, Exemple simple (WinForms, Windows) (+8 more)

### Community 74 - "MediaImage"
Cohesion: 0.20
Nodes (6): MediaCore, MediaImage, Client, HasImage, StyleKeyOverride, Url

### Community 76 - "ChatPanel.Render"
Cohesion: 0.18
Nodes (3): ContactRow, HasUnread, Unread

### Community 78 - "ReservationCancel"
Cohesion: 0.31
Nodes (4): ReservationCancel, Ask, IdempotencyKey, Preview

### Community 79 - "SaleView.SearchAsync"
Cohesion: 0.22
Nodes (3): SearchTurns, ServiceFamilies, SearchTurnsTests

### Community 80 - "AgendaView.Render"
Cohesion: 0.18
Nodes (3): AgendaDay, NowMarker, TeamMember

### Community 83 - "SessionAccess.CanView"
Cohesion: 0.26
Nodes (4): SessionAccess, CanPickCustomer, SessionAccessTests, UndeclaredView

### Community 84 - "PetPage"
Cohesion: 0.32
Nodes (4): PetPage, PetPages, PetPagesTests, First

### Community 85 - "FakeLink"
Cohesion: 0.17
Nodes (5): FakeLink, Events, Headers, Open, Requests

### Community 90 - "MissingExtension"
Cohesion: 0.21
Nodes (7): MissingExtension, CashRounding, None, NotReceived, PetsOnPost, PetsOnServer, RequiredExtensions

### Community 93 - "ChatPanel.RenderConversation"
Cohesion: 0.25
Nodes (5): Bubble, HasText, HasTime, Reports, ReportRow

### Community 97 - "AdoptionBadge"
Cohesion: 0.18
Nodes (7): AdoptionBadge, Done, Free, Held, Wait, AdoptionCard, AdoptionTrait

### Community 101 - "MedalMark"
Cohesion: 0.22
Nodes (3): MedalMark, Logo, Size

### Community 106 - "README.md"
Cohesion: 0.31
Nodes (4): Lancer, Où regarder, Simple Pet Store (WinForms), `SimplePetStore.Core`, un fichier par sujet

### Community 108 - "PetAvatar"
Cohesion: 0.22
Nodes (4): PetAvatar, Initial, PetName, PhotoUrl

### Community 113 - "AGENTS.md"
Cohesion: 0.25
Nodes (7): Build and test, Documentation for agents, Documentation MCP server, Rules, Talking to the server, Usage terms, What this repository is

### Community 118 - "RefundCreditTests"
Cohesion: 0.32
Nodes (3): RefundCreditTests, English, French

### Community 124 - "Building software for a business"
Cohesion: 0.29
Nodes (7): 1. Know the business before writing code, 2. Build only what StillDeep does, 3. One post per workplace, with its own screens, 4. Design it, then look at it, 5. What the demo gives, and what it does not, 6. Before saying it is done, Building software for a business

### Community 126 - "Icon"
Cohesion: 0.33
Nodes (3): Icon, Kind, Size

### Community 131 - "ServiceFamily"
Cohesion: 0.40
Nodes (4): ServiceFamily, Grooming, Walks, ServiceFamilyTests

### Community 132 - "StyledProperty"
Cohesion: 0.40
Nodes (3): GateCard, Subtitle, Title

### Community 133 - "CardSaleProblem"
Cohesion: 0.40
Nodes (5): CardSaleProblem, NeedsCustomer, None, NotAllowed, NotForSale

## Knowledge Gaps
- **282 isolated node(s):** `SignedIn`, `DemoPassword`, `Current`, `LastSale`, `InPayment` (+277 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 516 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **67 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `PostScreen` connect `PostScreen` to `RentalsPanel`, `Task`, `CustomerFilesTab`, `PostScreenTests.Post`, `StillDeep.Examples.PetStore.Screen`, `SaleCart`, `SaleCartTests.OpenAsync`, `BookingDialog`, `RefundDraft`, `Lang`, `StillDeepPost`, `SaleReceipt`, `PosDialog`, `Fact`, `Guid`, `MainShell`, `HistoryView`, `Func`, `ShiftCloseDialog`, `SaleView.LoadCatalogAsync`, `SessionState`, `SaleView.SellCardAsync`, `DateTime`, `ShiftOpenView`, `LoginView`, `PosView`, `PetStoreApp`, `PosDialog.L`, `PosContext`, `Adoption`, `AgendaTests.Toronto`, `IReadOnlyList`, `InteractionChoiceDialog`, `StillDeep Pet Store`, `StillDeep Pet Store`, `MediaImage`, `ChatCore`, `ReservationCancel`, `SaleView.SearchAsync`, `FakeLink`, `TileArt`, `AgendaView.LoadAsync`, `MissingExtension`, `ShiftPickerDialog.LoadAsync`, `PauseView`, `List`, `DevicesCore`, `PetReservationDialog.ShowAsync`, `PetStoreApp.WatchPrintsAsync`, `AGENTS.md`, `PetPhotos.OfDocumentsAsync`, `PetNames`?**
  _High betweenness centrality (0.094) - this node is a cross-community bridge._
- **Are the 3 inferred relationships involving `SaleView` (e.g. with `MainShell.Tabs()` and `AdoptionView.AdoptionView()`) actually correct?**
  _`SaleView` has 3 INFERRED edges - model-reasoned connections that need verification._
- **What connects `SignedIn`, `DemoPassword`, `Current` to the rest of the system?**
  _282 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `SaleView` be split into smaller, more focused modules?**
  _Cohesion score 0.05906553041434029 - nodes in this community are weakly interconnected._
- **Why does `SaleView` connect `SaleView` to `StillDeep.Examples.PetStore.Shell.Dialogs`, `RentalsPanel`, `Task`, `CustomerFilesTab`, `StillDeep.Examples.PetStore.Screen`, `SaleCart`, `SaleReceipt`, `MainShell`, `Func`, `CartLine`, `PosDialog.Fail`, `SaleView.LoadCatalogAsync`, `PaymentView`, `SaleView.SellCardAsync`, `RefundDialog`, `PosView`, `MainShell.Tabs`, `SaleView.SearchAsync`, `SessionAccess.CanView`, `TileArt`, `SaleView.OnScannedAsync`, `Cart`, `List`, `Interaction`, `PetPhotos.OfDocumentsAsync`, `SaleView.DiscountAsync`?**
  _High betweenness centrality (0.039) - this node is a cross-community bridge._
- **Should `StillDeep.Examples.PetStore.Shell.Dialogs` be split into smaller, more focused modules?**
  _Cohesion score 0.07598371777476255 - nodes in this community are weakly interconnected._
- **Why does `PosDialog` connect `PosDialog` to `StillDeep.Examples.PetStore.Shell.Dialogs`, `SaleCart`, `BookingDialog`, `Lang`, `PostScreen`, `BookingDialog`, `ShiftCloseDialog`, `PosDialog.Fail`, `RefundDialog`, `PosDialog.L`, `PosContext`, `DialogFooter`, `InteractionChoiceDialog`, `ScanCapture`, `ShiftPickerDialog.LoadAsync`, `Money`, `MainShell.L`, `PetReservationDialog.ShowAsync`, `PaymentView.ChooseLocationAsync`, `Rental`, `SplitDialog.ConfirmAsync`, `CustomerEditDialog`, `ItemOptionsDialog`, `TenderDialog`?**
  _High betweenness centrality (0.037) - this node is a cross-community bridge._