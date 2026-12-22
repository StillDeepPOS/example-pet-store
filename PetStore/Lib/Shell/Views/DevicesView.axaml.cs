using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Styling;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using ContractEvent = StillDeep.Intelligence.Contracts.V1.Event;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>A list choice: the code the contract takes, the label the employee reads.</summary>
public sealed record Choice(string Code, string Label)
{
    public override string ToString() => Label;
}

/// <summary>A print destination and the printer this post gives it.</summary>
public sealed class PrinterRow
{
    public required string StationId { get; init; }
    public required string Label { get; init; }
    public required string TestLabel { get; init; }

    /// <summary>First entry: the system's default printer (empty name for the contract).</summary>
    public required IReadOnlyList<string> Printers { get; init; }
    public required IReadOnlyList<Choice> Papers { get; init; }
    public required IReadOnlyList<Choice> Modes { get; init; }

    public string Printer { get; set; } = string.Empty;
    public Choice Paper { get; set; } = null!;
    public Choice Mode { get; set; } = null!;

    /// <summary>Direct transport address: 192.168.1.50:9100, COM3:38400, queue name for USB.</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>What the post had saved: only the changed rows are sent again.</summary>
    public PrintingBinding Saved { get; init; } = new();

    public bool HasChanged => !ToBinding().Equals(Saved);

    private string PrinterName => Printer == Printers[0] ? string.Empty : Printer;

    /// <summary>For USB without an address, the queue chosen in the list serves as the address.</summary>
    public string EffectiveEndpoint => Mode.Code switch
    {
        "os_driver" => string.Empty,
        "escpos_usb" when Endpoint.Trim().Length == 0 => PrinterName,
        _ => Endpoint.Trim(),
    };

    public PrintingBinding ToBinding() => new()
    {
        StationId = StationId,
        Transport = Mode.Code,
        PrinterName = PrinterName,
        Endpoint = EffectiveEndpoint,
        PaperKind = Paper.Code,
    };
}

/// <summary>A post reader as the screen edits it: kind, this machine's port, speed, read, name.</summary>
public sealed class ReaderRow : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public required IReadOnlyList<Choice> Kinds { get; init; }
    public required IReadOnlyList<Choice> Sources { get; init; }

    /// <summary>Speeds accepted by the post (<c>ScanReaderRules.baud_rates</c>).</summary>
    public required IReadOnlyList<int> BaudRates { get; init; }
    public required IReadOnlyList<string> Ports { get; init; }

    /// <summary>Port and speed are edited only for serial: the screen follows the chosen kind.</summary>
    public Choice Kind
    {
        get;
        set
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSerial)));
        }
    } = null!;

    public string? PortName { get; set; }
    public int BaudRate { get; set; }
    public Choice Source { get; set; } = null!;
    public string Label { get; set; } = string.Empty;
    public string State { get; init; } = string.Empty;

    public bool IsSerial => Kind.Code == nameof(ScanReaderKind.Serial);

    public ScanReader ToReader() => new()
    {
        Kind = Enum.Parse<ScanReaderKind>(Kind.Code),
        PortName = IsSerial ? (PortName ?? string.Empty).Trim() : string.Empty,
        BaudRate = BaudRate,
        Source = Enum.Parse<ScanSource>(Source.Code),
        Label = Label.Trim(),
    };
}

/// <summary>
/// The post's hardware through the contract: printers (<c>PrintingService</c>), readers (<c>ScanService</c>), offline code
/// keys (<c>SyncStatus.offline_keys</c>) and theme. Printers and ports exist only on the machine where the post runs: they
/// are chosen here and not in the Admin. Changing the hardware requires post.devices, checked again by the post.
/// </summary>
[RequiresPermission(DevicesPermission)]
public partial class DevicesView : PosView
{
    /// <summary>Right to change the post's hardware (management); without it, the tab is not offered.</summary>
    private const string DevicesPermission = "post.devices";

    private readonly List<PrinterRow> _printers = [];
    private readonly List<ReaderRow> _readers = [];
    private readonly IReadOnlyList<Choice> _papers;
    private readonly IReadOnlyList<Choice> _modes;
    private readonly IReadOnlyList<Choice> _kinds;
    private readonly IReadOnlyList<Choice> _sources;
    private ScanReaderRules _rules = new();
    private IReadOnlyList<string> _ports = [];

    /// <summary>Every call this tab makes to the POS core (DevicesView.Core.cs).</summary>
    private readonly DevicesCore _core;

    public DevicesView(PosContext context) : base(context)
    {
        _core = new DevicesCore(context.Screen);
        InitializeComponent();
        _papers = [new("roll_80", L("Rouleau 80 mm", "80 mm roll")), new("roll_58", L("Rouleau 58 mm", "58 mm roll")), new("page", L("Feuille", "Sheet"))];
        _modes = [new("os_driver", L("Pilote du système", "System driver")), new("escpos_tcp", L("ESC/POS réseau", "ESC/POS network")),
            new("escpos_usb", "ESC/POS USB"), new("escpos_serial", L("ESC/POS série", "ESC/POS serial"))];
        _kinds = [new(nameof(ScanReaderKind.Keyboard), L("Clavier (HID)", "Keyboard (HID)")), new(nameof(ScanReaderKind.Serial), L("Port série", "Serial port"))];
        _sources = [new(nameof(ScanSource.Barcode), L("Code-barre", "Barcode")), new(nameof(ScanSource.Rfid), "RFID"),
            new(nameof(ScanSource.Magstripe), L("Bande magnétique", "Magnetic stripe"))];

        PrintersTitle.Text = L("Imprimantes", "Printers");
        ReloadButton.Content = L("Relire", "Reload");
        SavePrintersButton.Content = L("Enregistrer", "Save");
        PrintersHead.Titles(L("Destination", "Destination"), L("Imprimante", "Printer"), L("Papier", "Paper"), L("Mode", "Mode"), L("Adresse", "Address"), string.Empty);
        NoPrinter.Text = L("Aucune destination d'impression sur ce poste.", "No print destination on this register.");
        ReadersTitle.Text = L("Lecteurs", "Readers");
        AddReaderButton.Content = L("Ajouter un lecteur", "Add a reader");
        SaveReadersButton.Content = L("Enregistrer", "Save");
        ReadersHead.Titles(L("Genre", "Kind"), L("Port", "Port"), L("Vitesse", "Speed"), L("Lecture", "Reads"), L("Nom", "Name"), L("État", "State"), string.Empty);
        KeysTitle.Text = L("Codes hors ligne", "Offline codes");
        ThemeTitle.Text = L("Thème de ce poste", "This register's theme");
        ThemeSystem.Content = L("Système", "System");
        ThemeLight.Content = L("Clair", "Light");
        ThemeDark.Content = L("Sombre", "Dark");
        ThemeSystem.Tag = ThemeVariant.Default;
        ThemeLight.Tag = ThemeVariant.Light;
        ThemeDark.Tag = ThemeVariant.Dark;
        ShowTheme();

        // No contract notice for the keys: read again with the post's link, which moves them forward.
        ListenContract(_ =>
        {
            ShowOfflineKeys();
            return Task.CompletedTask;
        }, ContractEvent.PayloadOneofCase.RegisterLinkChanged, ContractEvent.PayloadOneofCase.RegisterStartupChanged);
        Keep(Screen.Events.OnResumed(() =>
        {
            ShowOfflineKeys();
            return Task.CompletedTask;
        }));
    }

    public override async Task ShownAsync()
    {
        await LoadPrintersAsync();
        await LoadReadersAsync();
        await RefreshOfflineKeysAsync();
    }

    private void Say(string message, bool error)
    {
        BannerText.Text = message;
        Banner.Classes.Set("ok", !error);
        Banner.IsVisible = true;
    }

    // ---- Printers --------------------------------------------------------------------------------------------------------

    private async Task LoadPrintersAsync(bool keepNotice = false)
    {
        try
        {
            PrintingStationsResponse stations = await _core.PrintStationsAsync();
            List<string> printers = [L("(imprimante par défaut)", "(default printer)"), .. stations.LocalPrinters];
            _printers.Clear();
            foreach (PrintingStation station in stations.Stations)
            {
                PrintingBinding saved = station.Binding ?? new PrintingBinding();
                _printers.Add(new PrinterRow
                {
                    StationId = station.StationId,
                    Label = station.Name,
                    TestLabel = L("Tester", "Test"),
                    Printers = printers,
                    Papers = _papers,
                    Modes = _modes,
                    // A printer removed from the machine does not empty the list: the row goes back to the default one.
                    Printer = printers.Contains(saved.PrinterName) ? saved.PrinterName : printers[0],
                    Paper = _papers.FirstOrDefault(p => p.Code == saved.PaperKind) ?? _papers[0],
                    Mode = _modes.FirstOrDefault(m => m.Code == saved.Transport) ?? _modes[0],
                    Endpoint = saved.Endpoint,
                    Saved = new PrintingBinding
                    {
                        StationId = station.StationId,
                        Transport = string.IsNullOrEmpty(saved.Transport) ? "os_driver" : saved.Transport,
                        PrinterName = saved.PrinterName,
                        Endpoint = saved.Endpoint,
                        PaperKind = string.IsNullOrEmpty(saved.PaperKind) ? "roll_80" : saved.PaperKind,
                    },
                });
            }
            Printers.ItemsSource = null;
            Printers.ItemsSource = _printers;
            NoPrinter.IsVisible = _printers.Count == 0;
            bool canEdit = Screen.Can(DevicesPermission);
            SavePrintersButton.IsVisible = canEdit;
            Printers.IsEnabled = canEdit;
            if (!keepNotice) Banner.IsVisible = false;
        }
        catch (RpcException ex)
        {
            Say(Screen.Explain(ex), error: true);
        }
    }

    private async void OnReload(object? sender, RoutedEventArgs e)
    {
        await LoadPrintersAsync();
        await LoadReadersAsync();
        await RefreshOfflineKeysAsync();
    }

    /// <summary>Only touched rows are sent; a missing address for ESC/POS stops before anything is sent.</summary>
    private async void OnSavePrinters(object? sender, RoutedEventArgs e)
    {
        PrinterRow[] changed = [.. _printers.Where(r => r.HasChanged)];
        if (changed.FirstOrDefault(r => r.Mode.Code != "os_driver" && r.EffectiveEndpoint.Length == 0) is { } missing)
        {
            Say(L($"Indiquez l'adresse de l'imprimante ESC/POS pour {missing.Label}.", $"Enter the ESC/POS printer address for {missing.Label}."), error: true);
            return;
        }
        SavePrintersButton.IsEnabled = false;
        try
        {
            foreach (PrinterRow row in changed)
            {
                await _core.SavePrinterAsync(row.ToBinding());
            }
            Say(changed.Length == 0 ? L("Aucun changement.", "No changes.") : L("Imprimantes enregistrées.", "Printers saved."), error: false);
            if (changed.Length > 0) await LoadPrintersAsync(keepNotice: true);
        }
        catch (RpcException ex)
        {
            Say(Screen.Explain(ex), error: true);
        }
        finally
        {
            SavePrintersButton.IsEnabled = true;
        }
    }

    private async void OnTestPrinter(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not PrinterRow row) return;
        try
        {
            await _core.PrintTestPageAsync(row.ToBinding(), row.Label);
            Say(L($"Page de test envoyée pour {row.Label}.", $"Test page sent for {row.Label}."), error: false);
        }
        catch (RpcException ex)
        {
            Say(Screen.Explain(ex), error: true);
        }
    }

    // ---- Readers ---------------------------------------------------------------------------------------------------------

    private async Task LoadReadersAsync()
    {
        bool canEdit = Screen.Can(DevicesPermission);
        SaveReadersButton.IsVisible = canEdit;
        AddReaderButton.IsVisible = canEdit;
        Readers.IsEnabled = canEdit;
        try
        {
            ShowReaders(await _core.ReadersAsync());
        }
        catch (RpcException ex)
        {
            Say(Screen.Explain(ex), error: true);
        }
    }

    /// <summary>Readers in service, the machine's ports and the post's rules, as the post returns them.</summary>
    private void ShowReaders(ScanListReadersResponse readers)
    {
        _rules = readers.Rules ?? new ScanReaderRules();
        _ports = [.. readers.LocalPorts];
        _readers.Clear();
        foreach (ScanReaderStatus status in readers.Readers)
        {
            ScanReader reader = status.Reader ?? new ScanReader();
            _readers.Add(NewReader(reader.Kind, reader.PortName, reader.BaudRate, reader.Source, reader.Label, status.Problem switch
            {
                ScanReaderProblem.PortRefused => L("Port refusé", "Port refused"),
                ScanReaderProblem.PortUnavailable => L("Port fermé", "Port closed"),
                _ => L("Prêt", "Ready"),
            }));
        }
        ShowReaderRows();
    }

    private ReaderRow NewReader(ScanReaderKind kind, string port, int baudRate, ScanSource source, string label, string state) => new()
    {
        Kinds = _kinds,
        Sources = _sources,
        BaudRates = [.. _rules.BaudRates],
        Ports = _ports,
        Kind = _kinds.FirstOrDefault(k => k.Code == kind.ToString()) ?? _kinds[0],
        PortName = port,
        BaudRate = baudRate > 0 ? baudRate : _rules.DefaultBaudRate,
        Source = _sources.FirstOrDefault(s => s.Code == source.ToString()) ?? _sources[0],
        Label = label,
        State = state,
    };

    private void ShowReaderRows()
    {
        Readers.ItemsSource = null;
        Readers.ItemsSource = _readers;
        AddReaderButton.IsEnabled = _readers.Count < _rules.MaxReaders;
        // An empty table says why it is empty, instead of staying silent.
        NoReader.IsVisible = _readers.Count == 0;
        NoReader.Text = L("Aucun lecteur enregistré sur ce poste. « Ajouter un lecteur » en déclare un : douchette clavier ou lecteur série.",
            "No reader saved on this register. “Add a reader” declares one: keyboard scanner or serial reader.");
    }

    /// <summary>The first reader is the keyboard scanner; the next ones, serial readers on the first free port.</summary>
    private void OnAddReader(object? sender, RoutedEventArgs e)
    {
        if (_readers.Count >= _rules.MaxReaders) return;
        bool keyboard = _readers.Any(r => !r.IsSerial);
        _readers.Add(NewReader(keyboard ? ScanReaderKind.Serial : ScanReaderKind.Keyboard, keyboard && _ports.Count > 0 ? _ports[0] : string.Empty,
            0, ScanSource.Barcode, string.Empty, string.Empty));
        ShowReaderRows();
    }

    private void OnRemoveReader(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not ReaderRow row) return;
        _readers.Remove(row);
        ShowReaderRows();
    }

    private async void OnSaveReaders(object? sender, RoutedEventArgs e)
    {
        SaveReadersButton.IsEnabled = false;
        try
        {
            ShowReaders(await _core.SaveReadersAsync(_readers.Select(r => r.ToReader())));
            Say(L("Lecteurs enregistrés.", "Readers saved."), error: false);
        }
        catch (RpcException ex)
        {
            Say(Screen.Explain(ex), error: true);
        }
        finally
        {
            SaveReadersButton.IsEnabled = true;
        }
    }

    // ---- Offline keys ----------------------------------------------------------------------------------------------------

    /// <summary>Reads the post's state again, then shows its keys; without an answer, those already read.</summary>
    private async Task RefreshOfflineKeysAsync()
    {
        try
        {
            await Screen.RefreshSyncAsync();
        }
        catch (RpcException ex)
        {
            Screen.Report(ex);
        }
        ShowOfflineKeys();
    }

    private void ShowOfflineKeys()
    {
        HostOfflineKeys? keys = Screen.Sync.OfflineKeys;
        KeysText.Text = keys is null || keys.State == HostOfflineKeysState.Unavailable
            ? L("Clés indisponibles sur cette machine (voir le journal) : les reçus sortent sans code hors ligne.",
                "Keys unavailable on this machine (see the log): receipts print without an offline code.")
            : keys.State switch
            {
                HostOfflineKeysState.Approved => L("Approuvées, empreinte ", "Approved, fingerprint ") + keys.Fingerprint,
                HostOfflineKeysState.Pending => L("En attente d'approbation, empreinte ", "Waiting for approval, fingerprint ") + keys.Fingerprint,
                HostOfflineKeysState.Unknown => L("Serveur pas encore joint, empreinte ", "Server not reached yet, fingerprint ") + keys.Fingerprint,
                HostOfflineKeysState.Refused => L($"Refusées par le serveur ({keys.RefusalCode}), empreinte ", $"Refused by the server ({keys.RefusalCode}), fingerprint ") + keys.Fingerprint,
                _ => keys.Fingerprint,
            };
    }

    // ---- Theme -----------------------------------------------------------------------------------------------------------

    private void ShowTheme()
    {
        ThemeVariant current = Application.Current?.RequestedThemeVariant ?? ThemeVariant.Default;
        foreach (ToggleButton button in new[] { ThemeSystem, ThemeLight, ThemeDark }) button.IsChecked = Equals(button.Tag, current);
    }

    /// <summary>The theme changes right away and is kept on this machine for the next startup.</summary>
    private void OnTheme(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.Tag is not ThemeVariant variant || Application.Current is not { } app) return;
        app.RequestedThemeVariant = variant;
        ShowTheme();
        try
        {
            ThemeStore.Save(variant);
            ThemeNote.Text = L("Thème enregistré sur ce poste.", "Theme saved on this register.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ThemeNote.Text = L("Thème appliqué, mais non enregistré : ", "Theme applied, but not saved: ") + ex.Message;
        }
    }
}
