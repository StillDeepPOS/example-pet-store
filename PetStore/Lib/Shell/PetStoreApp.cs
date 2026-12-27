using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using StillDeep.Communication.Shared.DTOs;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Extensions.Abstractions;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Pos.Lib;
using StillDeep.Pos.Lib.Devices;
using StillDeep.Pos.Lib.Events;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Host of a pet store desktop post (Windows and Linux). In order: the theme, the Pos.Lib post started in this process, the
/// contract served on its direct link (<see cref="PostScreen"/>, all the screens see), the required extensions, then the
/// post window (<see cref="MainShell"/>). Only this file (and the keyboard scanner, <see cref="ScanCapture"/>) names
/// StillDeep.Pos.Lib: the screens only read the contract.
/// </summary>
public sealed class PetStoreApp(Lang lang, PostDesign design) : Application
{
    private PosApplication? _pos;
    private PostScreen? _screen;
    private SaleCart? _cart;
    private PrintPreviewFeed? _previews;
    private IDisposable? _firstLink;

    /// <summary>Startup read refused before the post window exists: told when it opens, once.</summary>
    private string? _startupWarning;
    private StartWindow? _start;
    private MainShell? _shell;

    /// <summary>Entry point of a post's executable; without a <paramref name="design"/>, the example's register.</summary>
    public static int Run(string[] args, PostDesign? design = null)
    {
        // Avalonia's controls (calendar, time) follow the screen's language, not Windows'.
        Lang lang = Lang.Of(args, CultureInfo.CurrentUICulture);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = lang.Culture;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = lang.Culture;
        return Configure(lang, design ?? PostDesign.Register).UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>The application with its embedded fonts, without a window system: the layout tests run it headless.</summary>
    internal static AppBuilder Configure(Lang lang, PostDesign design)
        => AppBuilder.Configure(() => new PetStoreApp(lang, design))
            .ConfigureFonts(fonts => fonts.AddFontCollection(new EmbeddedFontCollection(
                new Uri("fonts:PetStore", UriKind.Absolute),
                new Uri("avares://StillDeep.Examples.PetStore.Shell/Fonts", UriKind.Absolute))));

    /// <summary>Avalonia's Fluent theme, then the « Médaille » palette and styles; light or dark as chosen on the post (Devices), otherwise as the system.</summary>
    public override void Initialize()
    {
        // Application name for the system (Linux dock and taskbar, macOS menu): the post, not « Avalonia Application ».
        Name = design.Title(lang);
        // Fluent's accent (checked chips, checkboxes, selection, calendar) takes the palette's green instead of Windows' blue;
        // Fluent derives the dark shade of the light theme and the light shade of the dark theme by itself.
        Color accent = Color.Parse("#FF1F6B57");
        Styles.Add(new FluentTheme
        {
            Palettes =
            {
                [ThemeVariant.Light] = new ColorPaletteResources { Accent = accent },
                [ThemeVariant.Dark] = new ColorPaletteResources { Accent = accent },
            },
        });
        Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://StillDeep.Examples.PetStore.Shell/"))
        {
            Source = new Uri("avares://StillDeep.Examples.PetStore.Shell/Theme/Palette.axaml"),
        });
        if (design.Logo is { } logo) Resources[Ui.MedalMark.LogoKey] = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(logo));
        // The post's own colours, after the example's: the last dictionary wins.
        if (design.Palette is { } palette) Resources.MergedDictionaries.Add(new ResourceInclude(palette) { Source = palette });
        Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://StillDeep.Examples.PetStore.Shell/"))
        {
            Source = new Uri("avares://StillDeep.Examples.PetStore.Shell/Theme/Icons.axaml"),
        });
        Styles.Add(new StyleInclude(new Uri("avares://StillDeep.Examples.PetStore.Shell/"))
        {
            Source = new Uri("avares://StillDeep.Examples.PetStore.Shell/Theme/Controls.axaml"),
        });
        RequestedThemeVariant = ThemeStore.Load();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // An exception in a screen handler does not close the register: the employee reads the notice, the sale stays.
            Dispatcher.UIThread.UnhandledException += KeepRegisterOpen;
            // Post window closed, the post stops cleanly before the application quits (ExitAsync).
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            ShowStart(desktop);
            _ = StartAsync(desktop);
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The post, the contract, the required extensions, then the post window in place of the startup one.</summary>
    private async Task StartAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            PosSettings settings = PosApplication.LoadSettings();
            // The screens go through the contract: only it resumes a kept paid sale, the sale screen finds it again.
            settings.ScreensOnContract = true;
            // Each step of the startup (connection, extension downloads, sales sent) shown under the wait, on the UI thread.
            Progress<PosStartupSync> startup = new(sync => _start?.Show(StartupStep.Of(lang, sync)));
            _pos = await PosApplication.StartAsync(settings, Devices(), startup);
            // Keyboard scanner: a host device, captured for every window of the post.
            ScanCapture.Install(_pos);
            _screen = await PostScreen.OpenAsync((await _pos.Host.StartContractAsync()).Invoker, new PostScreenOptions
            {
                PostLabel = _pos.Settings.PostLabel,
                StoreName = design.StoreName,
                Culture = lang.Culture,
                DisplayLocale = lang.Culture.Name,
                // The contract's session and events delivered on the UI thread: the screens update there without a relay.
                Context = SynchronizationContext.Current,
                Fault = ex => System.Diagnostics.Trace.TraceWarning("Contract: {0}", ex.Message),
            });
            // Item and animal photos: read through the contract, like the rest.
            Ui.MediaImage.Client = _screen.Client;
            await UseScreenLanguageAsync(_screen);
            await WatchPrintsAsync(_screen);
            _cart = SaleCart.Open(_screen, _pos.Settings.AutoFinalize);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _start?.Refuse(lang.L("Démarrage du poste", "Starting the register"), PosFormat.Explain(ex));
            return;
        }

        if (await MissingExtensionAsync(_screen, _screen.ServerConnected) is { } missing)
        {
            Refuse(missing.Kind, missing.Message);
            return;
        }
        if (!_screen.ServerConnected)
        {
            _firstLink = _screen.Events.Listen(OnFirstLinkAsync, Event.PayloadOneofCase.RegisterLinkChanged);
        }

        _shell = new MainShell(new PosContext(lang, _screen, _cart) { Design = design });
        _shell.Closed += (_, _) => _ = ExitAsync(desktop);
        desktop.MainWindow = _shell;
        _shell.Show();
        if (_startupWarning is { } warning)
        {
            _startupWarning = null;
            _shell.Notify(warning, warning: true);
        }
        StartWindow? start = _start;
        _start = null;
        start?.Close();
    }

    /// <summary>Startup window: the medal and the wait, then a refusal to read; closing it quits the application.</summary>
    private void ShowStart(IClassicDesktopStyleApplicationLifetime desktop)
    {
        StartWindow start = new(lang, design);
        start.Closed += (_, _) =>
        {
            if (ReferenceEquals(_start, start)) _ = ExitAsync(desktop);
        };
        _start = start;
        desktop.MainWindow = start;
        start.Show();
    }

    private async Task ExitAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        await StopAsync();
        desktop.Shutdown();
    }

    /// <summary>
    /// Counter hardware, through the system: Windows through its print driver, Linux and macOS through CUPS (<c>lp</c>, ESC/POS
    /// on a raw queue, drawer through the printer). The system's printers are bound to destinations in the Devices tab.
    /// </summary>
    private static IPosDevices Devices()
    {
#if WINDOWS
        return new StillDeep.Pos.Devices.Windows.WindowsPosDevices();
#else
        return new CupsPosDevices();
#endif
    }

    /// <summary>Items, categories and payment methods in the post's language.</summary>
    private static async Task UseScreenLanguageAsync(PostScreen screen)
    {
        try
        {
            await StartupCore.SetScreenLanguageAsync(screen);
        }
        catch (RpcException ex)
        {
            System.Diagnostics.Trace.TraceWarning("Contract: language of the post refused ({0}).", ex.Status.Detail);
        }
    }

    /// <summary>Demo printer (<c>shows_previews</c>): each print opens in its own window, at the paper's size.</summary>
    private async Task WatchPrintsAsync(PostScreen screen)
    {
        try
        {
            if (!await StartupCore.ShowsPrintPreviewsAsync(screen)) return;
        }
        catch (RpcException)
        {
            return;
        }
        _previews = screen.WatchPrintPreviews(print =>
        {
            new PrintWindow(print, lang).Show();
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Customers, sale, grooming and agenda are built on the Pets extension: missing from the post, or from the server (no pet
    /// type), the post does not open; nor without cash rounding. Server unreachable: only the post is checked. A refused read
    /// is told in the post window, which opens anyway.
    /// </summary>
    private async Task<(MissingExtension Kind, string Message)?> MissingExtensionAsync(PostScreen screen, bool serverJoined)
    {
        MissingExtension missing;
        try
        {
            missing = await RequiredExtensions.CheckAsync(screen, serverJoined);
        }
        catch (RpcException ex)
        {
            Warn(screen.Explain(ex));
            return null;
        }
        string? message = missing switch
        {
            MissingExtension.CashRounding => lang.L("L'extension Arrondi du comptant (cash_rounding) n'est pas chargée sur ce poste : le comptant serait payé au cent. Le poste la reçoit du serveur : activez-la dans l'Admin, page Extensions, puis relancez le poste.",
                "The Cash rounding extension (cash_rounding) is not loaded on this register: cash would be paid to the cent. The register receives it from the server: enable it in the Admin, Extensions page, then restart the register."),
            MissingExtension.PetsOnPost => lang.L("L'extension Animaux (pets) n'est pas chargée sur ce poste. Le poste la reçoit du serveur : activez-la dans l'Admin, page Extensions, puis relancez le poste.",
                "The Pets extension (pets) is not loaded on this register. The register receives it from the server: enable it in the Admin, Extensions page, then restart the register."),
            MissingExtension.PetsOnServer => lang.L("Le serveur (Server.Service) n'a pas l'extension Animaux (pets) : aucun type d'animal. Activez-la dans l'Admin, page Extensions, puis redémarrez Server.Service.",
                "The server (Server.Service) does not have the Pets extension (pets): no pet species. Enable it in the Admin, Extensions page, then restart Server.Service."),
            MissingExtension.NotReceived => lang.L("Le serveur (Server.Service) n'a pas répondu : ce poste n'a pas encore reçu ses extensions (Animaux, Arrondi du comptant), il les télécharge à la connexion.\n\nVérifiez que ce poste joint le serveur (README, section Réseau), puis relancez-le.",
                "The server (Server.Service) did not answer: this register has not received its extensions yet (Pets, Cash rounding), it downloads them when it connects.\n\nCheck that this register reaches the server (README, Network section), then restart it."),
            _ => null,
        };
        return message is null ? null : (missing, message);
    }

    /// <summary>Startup notice: told in the post window, or kept until it opens.</summary>
    private void Warn(string message)
    {
        if (_shell is { } shell) shell.Notify(message, warning: true);
        else _startupWarning = message;
    }

    /// <summary>Post opened offline: the server is checked when it first comes back (<c>register_link_changed</c>).</summary>
    private async Task OnFirstLinkAsync(Event received)
    {
        if (!RequiredExtensions.Joined(received.RegisterLinkChanged) || _screen is not { } screen) return;
        _firstLink?.Dispose();
        _firstLink = null;
        if (await MissingExtensionAsync(screen, serverJoined: true) is { } missing) Refuse(missing.Kind, missing.Message);
    }

    /// <summary>The post's refusal: the title names the missing extension; the startup window tells it and closes the application.</summary>
    private void Refuse(MissingExtension kind, string message)
    {
        (string french, string english) = RequiredExtensions.Title(kind);
        if (_start is null && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            ShowStart(desktop);
            MainShell? shell = _shell;
            _shell = null;
            // Hidden, not closed: only the refusal window, once closed, quits the application.
            shell?.Hide();
        }
        _start?.Refuse(lang.L(french, english), message);
    }

    /// <summary>An exception in a screen handler does not close the register: it is told as a notice.</summary>
    private void KeepRegisterOpen(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (e.Exception is OutOfMemoryException) return;
        e.Handled = true;
        if (_pos is { } pos) pos.Events.Notice(PosFormat.Explain(e.Exception), PosNoticeKind.Warning);
    }

    /// <summary>On close: the sale, the contract, then the post, in that order.</summary>
    private async Task StopAsync()
    {
        _firstLink?.Dispose();
        if (_previews is { } previews) await previews.DisposeAsync();
        if (_cart is { } cart) await cart.DisposeAsync();
        if (_screen is { } screen) await screen.DisposeAsync();
        if (_pos is { } pos) await pos.DisposeAsync();
        _previews = null;
        _cart = null;
        _screen = null;
        _pos = null;
    }
}
