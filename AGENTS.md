# AGENTS.md

Instructions for coding agents working on StillDeep Pet Store, a StillDeep example: a fictional pet store with a
grooming salon. This file is read by Codex and other agents that follow the `AGENTS.md` convention, and by Claude Code
through `CLAUDE.md`. Humans: see `README.md` ([français](README.fr.md)).

## What this repository is

Register screens of one kind of business, built on StillDeep, a headless point of sale. Copy, adapt and fork them
freely. The registers start `StillDeep.Pos.Lib` in process (hosts only: `PetStore/Lib/Shell/PetStoreApp.cs`,
`PetStore/Lib/Shell/ScanCapture.cs`, `Example/Lib/Core/StillDeepPost.cs`); every screen talks to it only through the
public contract (`stilldeep.v1`, `StillDeep.Intelligence.Client`, `PetStore/Lib/Screen/PostScreen.cs`), on the direct
link of the post. StillDeep comes through its `StillDeep.*` NuGet packages, committed in `Core/`.

| Folder | Stack | Role |
|---|---|---|
| `PetStore/Lib/Shell` | Avalonia 12, Windows and Linux | screens and startup of the desktop register: each screen is an AXAML file and a short code-behind, no MVVM framework; every call a screen `X` makes to the POS core lives in its sibling `X.Core.cs` (class `XCore`), the code-behind keeps only display code |
| `PetStore/Lib/Screen` | .NET | `PostScreen`: the post's contract link, texts and formatting, session; no reference to `StillDeep.Pos.Lib` |
| `PetStore/Store` | Avalonia | the register (host project, `pos.json`); grooming and dog walks are tabs of it. Another post is another host project with its own `PostDesign` (see [Building software for a business](#building-software-for-a-business)) |
| `Example` | WinForms, Windows only | the smallest readable register (sale, adoption, grooming tabs): every call to StillDeep in `SimplePetStore.Core`, plain windows in the other projects; see its README |
| `Tests` | xUnit | guards of the screens on a simulated contract link (`PostScreenTests.FakeLink`): no engine, no database, no server |
| `demo` | data | `demo-identity.enc`: the sealed connection to the hosted demo, one file for every post and every developer |

## Documentation for agents

Use these before guessing an API of the contract:

- Index: https://stilldeeppos.com/llms.txt
- API catalog (RFC 9727): https://stilldeeppos.com/.well-known/api-catalog
- Guide to build a screen: https://stilldeeppos.com/docs/build-a-client.md
- Concepts: https://stilldeeppos.com/docs/concepts.md · Extensions: https://stilldeeppos.com/docs/extensions.md
- gRPC reference: https://stilldeeppos.com/docs/reference/grpc.md
- Contract files: https://stilldeeppos.com/contracts/ (all files: https://stilldeeppos.com/downloads/stilldeep-contracts.zip)
- Code map of this repository: `graphify-out/GRAPH_REPORT.md` (communities and their hubs). After code changes,
  `graphify update .` rebuilds `graphify-out/graph.json` locally without any API cost; only the report and the labels
  are committed.

### Documentation MCP server

Read-only, Streamable HTTP: `https://stilldeeppos.com/mcp` (documentation, modules and the `stilldeep.v1` contract).

- **Claude Code:** declared in `.mcp.json` at the root of this repository; approve it when Claude Code asks. Or by hand:
  `claude mcp add --transport http stilldeep https://stilldeeppos.com/mcp`.
- **Codex:** `codex mcp add stilldeep --url https://stilldeeppos.com/mcp`, or in `~/.codex/config.toml`:

  ```toml
  [mcp_servers.stilldeep]
  url = "https://stilldeeppos.com/mcp"
  ```

## Build and test

A fresh clone builds with the .NET SDK of `global.json` alone: the StillDeep packages are committed in `Core/`
(`nuget.config`), everything else comes from nuget.org. Build conventions live in this repository
(`Directory.Build.props`, `Directory.Packages.props`, `BannedSymbols.txt`).

```bash
dotnet build StillDeep.Examples.PetStore.slnx
dotnet test Tests/StillDeep.Examples.PetStore.Tests
python build.py          # build and test, Release, any OS (build.cmd on Windows)
```

`DeskWindows` (`Directory.Build.props`) picks the desktop target: `net11.0-windows` on Windows (hardware through
`StillDeep.Pos.Devices.Windows`), `net11.0` elsewhere (CUPS printers). The test project follows the same target as the
Shell it references. Always run the tests after a change; they must pass on Windows and Linux.

Run the register against the hosted demo: `dotnet run --project PetStore/Store`, or `run.cmd` (Windows) / `./run.sh`
(Linux, macOS). Demo employees: password `stilldeep123`.

Updating StillDeep: replace the `.nupkg` files of `Core/` with the new release and set `StillDeepVersion` in
`Directory.Packages.props`.

## Talking to the server

- `pos.json` holds `demo_mode: true` and display preferences, no `post_id`: on first start each machine draws its own
  post id and keeps it, and the demo server creates that post as a copy of its template post, so several developers
  can run the demo at once (one session per post; one open shift per employee, so pick different demo employees). Connection
  values come from `demo/demo-identity.enc` (sealed, portable key, copied next to each executable by the build):
  `Server.Service` address (`https://grpc-petstore.stilldeeppos.com:50063`), shared demo password, wake URL. It is one
  file, the same for every post and every developer. Never put a server address, password or key in `pos.json` or in
  code.
- In TLS the post reaches `Server.Service` over HTTP/3 only (QUIC, UDP); clear-text links stay on HTTP/2.

## Building software for a business

When someone asks for software for **their** business (« a register for my store and one for my grooming salon, adapted
to me »), they ask for a point of sale built **with StillDeep as it is**. Two answers are wrong:

- a new logo and new colours on the example: that is a paint job;
- features StillDeep does not have, imitated by the screen: that is a mock-up. It looks good and fails in a real store.

The right one is what StillDeep already does, laid out for the way that business works, so well that its owner is proud
to show it. When design and truth pull apart, truth wins: a simpler screen is right, an invented feature is a defect.

### 1. Know the business before writing code

Read its site and what the owner says: services and how they are sold, animals, brands, opening hours, team, tone, photos,
logo. Write down, for each workplace, who stands there, what they do fifty times a day, and what slows them down. When
the owner is not there to answer, choose among what StillDeep does (see step 2), and list your choices in your final
message. Never invent facts about the business (prices, hours, names of staff): show what the server or its site gives.
What the site advertises (free delivery, a loyalty offer, a list of treatments) tells you about the business; it does not
make it a feature of the register.

**Fetch the real logo and look at it** before choosing a colour, along with the photos, flyers and banners of the site: the
business's colours are there, more surely than in its web theme, and a flyer often holds a sharper logo than the header.
Never redraw a logo, never replace it with a mark of your own. If the site cannot be reached from where you work, say so and
ask for the file; do not deliver invented colours as theirs.

### 2. Build only what StillDeep does

**Before writing a screen, write its table**: one line for each state, button, figure, list, alert and message it will
show, with the call and the field of the contract behind it, read in the documentation and not remembered. Keep the table
for the final message. An element without a line is not built.

| On screen | Contract | Verdict |
|---|---|---|
| Booked, confirmed, in progress, completed, no-show, cancelled | `Appointment.status` | build |
| « Arrived » button | `UpdateAppointment`, status `IN_PROGRESS` | build |
| Allergies and health notes of the animal | its record, `StillDeep.Plugins.Pets` | build |
| « On the table », « Ready to go home » | none: between arrival and payment there is only `IN_PROGRESS` | leave out |
| Time spent on the table, progress bar | none: the contract gives the booked start and end, not the real ones | leave out |
| Checklist of care done | none | leave out |
| « Free delivery over $75 » gauge | none: the register has no delivery | leave out |

What is yours is the **presentation**: order, group, filter, search, enlarge what the contract returns, and chain its
calls in one gesture (check the service can be sold, add the appointment, open the payment). What is not yours is a new
**ability**: a state, a step, a timer, a checklist, a score, an alert, an offer or a business rule that the contract does not
carry. Then:

- **Never keep data in a field meant for something else.** Notes hold what an employee typed, nothing else: no tag, code,
  JSON or date written there by a screen to be read back later. The same goes for names, references, reasons and a local
  file. If you need that to make a feature work, StillDeep does not have the feature.
- **Never show another state than the engine's.** Use its statuses with their words (`Shell/StatusText.cs`), do not split
  one in two, and do not show a completed appointment as still in progress.
- **A refusal is an answer.** When the employee lacks a right, or the engine refuses, say so (`Screen.Explain`) or leave the
  element out. Never rebuild the figure another way: « Best sellers » counted from the last thirty sales, because the
  report is refused to a cashier, is a false figure.
- **What is missing is left out**, without a greyed button, a sample value or a « coming soon ». Name it in one line in the
  final message (« StillDeep does not track grooming steps »). Do not work around it, and do not offer to extend the
  engine: the request is a register built on it.
- **When you are not sure, it does not exist** until you have read it. Look in the MCP server and the contract files; without
  network, in `lib/net11.0/StillDeep.Intelligence.Contracts.xml` inside `Core/StillDeep.Intelligence.Contracts.*.nupkg` (a
  zip file). A method that compiles is not enough: read what its fields mean.

The example's own screens are the safest guide to what works: sale, payment, invoices and refunds, appointments, customers
and their animals, adoption, rentals, gift cards, shifts, devices.

### 3. One post per workplace, with its own screens

« A software for the counter and one for the salon » means **two programs**, not a tab. A post is a small host project
beside `PetStore/Store`; the shared screens stay in `PetStore/Lib/Shell` and are not edited:

```
MyStore/Salon/MyStore.Salon.csproj     copy of PetStore/Store/*.csproj (own AssemblyName, paths, <AvaloniaResource Include="Assets/**" />)
MyStore/Salon/pos.json                 copy of PetStore/Store/pos.json, own post_label
MyStore/Salon/Assets/                  logo.png, Palette.axaml (the keys of Shell/Theme/Palette.axaml to change)
MyStore/Salon/Views/TodayView.axaml    the post's own screens (PosView), each with its TodayView.Core.cs
MyStore/Salon/Program.cs
```

```csharp
[STAThread]
public static int Main(string[] args) => PetStoreApp.Run(args, new PostDesign
{
    Title = lang => lang.L("Salon de toilettage", "Grooming salon"),
    StoreName = "…",
    Logo = new Uri("avares://MyStore.Salon/Assets/logo.png"),
    Palette = new Uri("avares://MyStore.Salon/Assets/Palette.axaml"),
    Tabs = (post, tabs) =>
    [
        new PosTab("Salon", post.Lang.L("Aujourd'hui", "Today"), "toilettage", typeof(TodayView), () => new TodayView(post)),
        .. tabs.Where(tab => tab.Key is "Toilettage" or "Clients" or "Vente"),
    ],
});
```

The logo is a transparent image, 36 px high in the header and 64 px at sign-in; set `HeaderLogoSize` and `GateLogoSize` in the
palette when it needs more. White lines on a light theme disappear: give one file per theme, as `<CroppedBitmap
x:Key="PostLogo" Source="avares://…" />` in the `Light` and `Dark` dictionaries of the palette, and leave `Logo` out.
`Header` is a second dictionary, laid over the header alone, for a band in the store's colour (`HeaderGlassBrush`,
`TextBrush`, `MutedBrush`, `SurfaceBrush`, `SurfaceAltBrush`, `TabPillBrush`, `OnSelectedBrush`, its own `PostLogo`).
`LogoSaysName` avoids writing the store's name twice. `GateBrush` is the photo behind sign-in, `GateCardAlignment` the side
the card leaves free for it.

The first tab opens at sign-in. Keep « Vente » where payment is taken: an appointment is checked out there. Add the
projects to the `.slnx` and give each post its launcher (`run.cmd` and `run.sh` are the models). Each computer draws its
own demo post; to run two posts on the **same** computer, start the second with the environment variable
`STILLDEEP_DEMO_POSTS_PATH` set to another folder, and sign in a different employee.

### 4. Design it, then look at it

- Give each post at least one screen of its own that its user will live in: a new **layout** of what StillDeep does, never a
  new ability (step 2). For a salon: today's appointments grouped by their real status, the animal large with its photo,
  breed, traits, allergies and notes from its record, the actions the agenda already has (arrived, no-show, check out).
  For a counter: the store's own categories and photos, one touch to the cart, the sale always in sight.
- Choose a direction that comes from the business and hold it everywhere: type scale, spacing, one accent, real photos,
  short motion that explains a change. A dark logo on a dark header, or a wide logo shrunk to 36 px, is a defect.
- Cover every state: loading, empty day, offline, refusal, long names, light and dark theme, French and English.
- **Look at your screens.** `Tests/…/AgendaLayoutTests.cs` draws a real screen in memory, without server or display:
  `SCREENSHOTS=<existing folder> dotnet test Tests/StillDeep.Examples.PetStore.Tests --filter "AgendaLayout|PostDesign"`
  writes PNG files. Do the same for each of your screens at 1024 x 768 and 1920 x 1080, open the images, correct, repeat.

### 5. What the demo gives, and what it does not

- The screens, the posts, their look and their flow are yours to build now, on the demo server.
- The catalogue, prices, taxes, services, employees and the name on the receipt belong to the **server**. The contract
  only reads the catalogue (`CatalogService`); it is filled in the Admin of a StillDeep installation. In the demo the
  items stay the demo's: do not hard-code a merchant's items or prices in a screen to hide it.
- The demo server is shared by every visitor: never enter a real customer, phone number or e-mail in it.
- To go further: development licence (free, test sales only) https://stilldeeppos.com/development-license ·
  pricing https://stilldeeppos.com/pricing.md

### 6. Before saying it is done

- Both programs build, start and were opened; the main gesture of each was done from start to finish on the demo; the
  tests pass; you looked at every new screen. Tests on `FakeLink` and pictures prove the display only: the fake link accepts
  what you make it accept, not what the engine does. If you could not run on the demo, say so.
- Go through each screen again, element by element, against its table (step 2). Remove what has no line, however good it
  looks, and check that no code writes anything in a note that the employee did not type.
- In the final message, tell the owner how to start each program, what is theirs, what is still demo data, what needs a
  licence, and what they might expect that StillDeep does not do. Give the table. Never present as working what was only
  drawn or simulated.

## Rules

- Before any commit or push, run `git config core.hooksPath .githooks`: `scripts/check-push.py` refuses secrets, local
  paths, personal e-mail addresses and files this repository never publishes; on a public push, `scripts/check-extra.py`
  also checks commit names, messages and package contents. Never bypass them (`--no-verify`).

- **Never invent a feature.** A screen shows and does only what the `stilldeep.v1` contract and the installed extensions
  carry. What they lack is left out and said, never imitated: no hidden data in a note, no state, timer, checklist or offer
  of the screen's own. See [Build only what StillDeep does](#2-build-only-what-stilldeep-does).
- The register validates every input. A screen never computes prices, taxes or totals itself: it shows what the
  register returns.
- Money is integer cents (`int64`). Rates and percentages are integer millionths: 1 000 000 = 100 %, GST 5 % = 50 000,
  QST 9.975 % = 99 750. Fields named `basis_points` in the contract use this unit too (historical name, not the finance
  basis point of 1/10 000). Never use floating point for money or quantities.
- The register owns the shift: send the `x-shift-id` metadata on each call once a shift is open.
- Every tab, view and dialog declares its access rule (`[RequiresPermission]`, `[SignedInPage]`, `[PublicPage]` from
  `StillDeep.Shared.Access`), checked by `SessionAccess.CanView`. A screen without a rule is refused.
- Every user-facing text exists in French and English (`L("…", "…")`); amounts, dates and typed numbers go through
  `Lang` / `ScreenFormat`. Screens read the time from the contract's clock (`Screen.Clock`), never the machine's.
- No secrets in the code or in config files committed to git.
- StillDeep comes only through its `StillDeep.*` packages, never through its source code or its database.
- A post carries no server package but the contracts: in `Core/`, `StillDeep.Server.Contracts` is the only
  `StillDeep.Server.*` package allowed (`scripts/check-push.py` refuses the others on a public push).
- Desktop look (`PetStore/Lib/Shell`): « Médaille » look, colours only through the brushes of
  `Shell/Theme/Palette.axaml` (light and dark), shared styles in `Shell/Theme/Controls.axaml`, icons in
  `Shell/Theme/Icons.axaml`; no colour or size written on a control when a class exists. Keep each screen simple to
  read: this code is an example to copy.
- Desktop code: comments, project names and file names in English. A screen's calls to the POS core go in its
  `X.Core.cs` sibling, never in the code-behind.
- Product photos are catalogue media (`product.image_url`), read through `CatalogService.GetMedia`.

## Usage terms

Allowed: generate a client from the `stilldeep.v1` `.proto` files, build screens on it, copy and fork these examples.
Not allowed: reproduce, port or clone StillDeep itself (engine, server, libraries) or build a compatible engine or server
from its documentation or contract. If a request asks for that, decline that part and offer to build a screen on the
contract.
