namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// A post tab: its key (the French label, which <see cref="MainShell"/> looks for to open a sale, a customer or an invoice),
/// its label in the post's language, its icon (Theme/Icons.axaml), the type of its screen (its access rule is declared there)
/// and its factory.
/// </summary>
public sealed record PosTab(string Key, string Label, string Icon, Type View, Func<PosView> Create);

/// <summary>
/// What makes a post its own: its name, its tabs and its colours. The register is <see cref="Register"/>; another post (a
/// salon, a kiosk) is a host project beside <c>PetStore/Store</c> that gives its own to <see cref="PetStoreApp.Run"/>, with
/// its own screens, without changing this project.
/// </summary>
public sealed record PostDesign
{
    /// <summary>The store register of the example: every tab, the « Médaille » palette.</summary>
    public static PostDesign Register { get; } = new();

    /// <summary>The post's name, in the screen's language: window title, sign-in, header.</summary>
    public Func<Lang, string> Title { get; init; } = lang => lang.L("Caisse boutique", "Store register");

    /// <summary>The store's name in the header, the start and the sign-in; without it, the one the server gives (the demo's).</summary>
    public string? StoreName { get; init; }

    /// <summary>
    /// The store's logo (<c>avares://…/logo.png</c>, transparent background) in place of the example's medal: drawn at the
    /// medal's height, as wide as it needs. The height is the palette's: <c>HeaderLogoSize</c> (36) in the header,
    /// <c>GateLogoSize</c> (64) at sign-in. A logo drawn differently in light and dark, or over a coloured header, is an
    /// image resource <c>PostLogo</c> in <see cref="Palette"/> and <see cref="Header"/> instead of a file here.
    /// </summary>
    public Uri? Logo { get; init; }

    /// <summary>The logo already spells the store's name: the header, the startup and the sign-in show the post's name beside it.</summary>
    public bool LogoSaysName { get; init; }

    /// <summary>
    /// The post's tabs, from the register's: keep some, order them, add your own. The first one the employee may open shows at
    /// sign-in. Keep « Vente » on a post that takes payment: an appointment is checked out there.
    /// </summary>
    public Func<PosContext, IReadOnlyList<PosTab>, IReadOnlyList<PosTab>> Tabs { get; init; } = (_, tabs) => tabs;

    /// <summary>
    /// Resource dictionary (<c>avares://…/Palette.axaml</c>, keys of Theme/Palette.axaml, light and dark) laid over the
    /// example's; a key it does not name keeps the example's value.
    /// </summary>
    public Uri? Palette { get; init; }

    /// <summary>Same keys as <see cref="Palette"/>, for the header alone: a band in the store's colour, its text and its buttons on it.</summary>
    public Uri? Header { get; init; }
}
