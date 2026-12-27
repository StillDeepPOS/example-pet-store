using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using ByteString = Google.Protobuf.ByteString;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>Row of the Files tab: what the grid shows of a file, already in the post's language.</summary>
public sealed record FileRow(CustomerFile File, string Name, string Day, string Description, string Size, string AddedBy)
{
    /// <summary>Name read by accessibility (UI Automation) and the list: never the whole record.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// Files of the customer file, through the contract (<c>CustomerFileService</c>): the post's list filtered by its search
/// (<c>free_text</c>) and sorted here, adds one by one (a refusal does not stop the next ones), the AI's description awaited
/// in the background (<c>AwaitFileDescription</c>), file read in chunks (<c>ReadFile</c>) then opened by the system's
/// application.
/// </summary>
public partial class CustomerFilesTab : PosView
{
    /// <summary>Adding or editing a file of the customer file: the right to edit the customer's record.</summary>
    private const string FilesPermission = "member.update";

    /// <summary>Largest file a post adds before its first list: the one the server announces (25 MB).</summary>
    private const long DefaultUploadBytes = 26_214_400;

    /// <summary>The message given back to the customer file: add done or refusal (text, error).</summary>
    private readonly Action<string, bool> _say;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly HashSet<string> _waiting = [];
    private readonly StringComparer _names;

    private List<CustomerFile> _files = [];
    private CustomerFileLimits? _limits;
    private (Guid Member, int Generation)? _loaded;

    /// <summary>Search of the shown list: the empty list says « aucun fichier » or « aucun fichier pour… ».</summary>
    private string _searched = string.Empty;

    /// <summary>Number of the last read: an outdated list (next keystroke, another customer) is not shown.</summary>
    private int _read;
    private bool _busy;

    /// <summary>Every call this tab makes to the POS core (CustomerFilesTab.Core.cs).</summary>
    private readonly CustomerFilesCore _core;

    public CustomerFilesTab(PosContext context, Action<string, bool> say) : base(context)
    {
        _core = new CustomerFilesCore(context.Screen, _lifetime.Token);
        InitializeComponent();
        _say = say;
        _names = StringComparer.Create(Lang.Culture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);
        SearchBox.PlaceholderText = L("Chercher (nom, description, date, type...)", "Search (name, description, date, type...)");
        Sort.ItemsSource = new[] { L("Date (plus récent)", "Date (newest)"), L("Nom", "Name") };
        Sort.SelectedIndex = 0;
        OpenButton.Content = L("Ouvrir", "Open");
        EditButton.Content = L("Modifier", "Edit");
        AddText.Text = L("Choisir des fichiers", "Choose files");
        DropHint.Text = L("Sans description, l'IA décrit les fichiers de 10 Mo et moins.", "Without a description, the AI describes files of 10 MB or less.");
        FilesHead.Titles(L("Nom", "Name"), L("Date", "Date"), L("Description", "Description"), L("Taille", "Size"), L("Ajouté par", "Added by"));
        Drop.IsVisible = CanAdd;
        Drop.AddHandler(DragDrop.DragEnterEvent, (_, _) => Drop.Classes.Add("over"));
        Drop.AddHandler(DragDrop.DragLeaveEvent, (_, _) => Drop.Classes.Remove("over"));
        Drop.AddHandler(DragDrop.DropEvent, OnDrop);
        ShowState();
    }

    private bool CanAdd => Screen.Can(FilesPermission);

    /// <summary>Largest file a post adds (<c>max_upload_bytes</c>), otherwise the one the server announces.</summary>
    private long MaxUploadBytes => _limits is { MaxUploadBytes: > 0 } limits ? limits.MaxUploadBytes : DefaultUploadBytes;

    private CustomerFile? Selected => (Files.SelectedItem as FileRow)?.File;

    /// <summary>This customer's files; a customer file read again (same customer, other <paramref name="generation"/>) also reads its files again.</summary>
    public async void Show(Guid memberId, int generation)
    {
        if (_loaded == (memberId, generation)) return;
        bool sameMember = _loaded?.Member == memberId;
        _loaded = (memberId, generation);
        if (!sameMember)
        {
            _files = [];
            _searched = string.Empty;
            SearchBox.Text = string.Empty;
            Render();
        }
        await ReadAsync();
    }

    /// <summary>The search is done at the post (<c>free_text</c>) once the cashier pauses briefly.</summary>
    private async void OnSearchChanged(object? sender, TextChangedEventArgs e)
    {
        int read = ++_read;
        await Task.Delay(250);
        if (read == _read) await ReadAsync();
    }

    private void OnSortChanged(object? sender, SelectionChangedEventArgs e) => Render();

    /// <summary>The customer's files that match the search, and the post's bounds; only the last read is shown.</summary>
    private async Task ReadAsync()
    {
        if (_loaded is not { Member: var member } || member == Guid.Empty) return;
        int read = ++_read;
        string search = (SearchBox.Text ?? string.Empty).Trim();
        CustomerFilesResponse found;
        try
        {
            found = await _core.FilesAsync(member, search);
        }
        catch (RpcException ex) when (!_lifetime.IsCancellationRequested)
        {
            if (read == _read && _loaded?.Member == member) _say(Screen.Explain(ex), true);
            return;
        }
        if (read != _read || _loaded?.Member != member) return;
        _limits = found.Limits;
        _files = [.. found.Items];
        _searched = search;
        Render();
        foreach (CustomerFile file in found.Items.Where(f => f.Describing)) _ = WaitDescriptionAsync(file);
    }

    /// <summary>The sorted grid (most recent date first, or name), the selected file kept.</summary>
    private void Render()
    {
        string? kept = Selected?.FileId;
        IEnumerable<CustomerFile> sorted = Sort.SelectedIndex == 1
            ? _files.OrderBy(f => f.Name, _names)
            : _files.OrderByDescending(f => f.Date?.ToDateTime()).ThenByDescending(f => f.UploadedAt?.ToDateTime());
        List<FileRow> rows = [.. sorted.Select(RowOf)];
        Files.ItemsSource = rows;
        Files.SelectedItem = rows.Find(r => r.File.FileId == kept);
        EmptyText.IsVisible = rows.Count == 0;
        EmptyText.Text = _searched.Length == 0 ? L("Aucun fichier.", "No files.") : L($"Aucun fichier pour « {_searched} ».", $"No files for \"{_searched}\".");
        ShowState();
    }

    private FileRow RowOf(CustomerFile file) => new(
        file,
        file.Name,
        CustomerFiles.DayOf(file.Date)?.ToString(L("d MMM yyyy", "MMM d, yyyy"), Lang.Culture) ?? string.Empty,
        file.Describing && string.IsNullOrEmpty(file.Description) ? L("L'IA analyse le fichier…", "The AI is analyzing the file…") : file.Description,
        SizeOf(file.ByteSize),
        file.UploadedBy);

    private void OnFileSelected(object? sender, SelectionChangedEventArgs e) => ShowState();

    private void ShowState()
    {
        OpenButton.IsEnabled = Selected is not null && !_busy;
        EditButton.IsEnabled = CanAdd && Selected is not null;
        AddButton.IsEnabled = !_busy;
        DropText.Text = _busy
            ? L("Envoi en cours…", "Uploading…")
            : L("Glissez des fichiers ici ou choisissez-les (25 Mo au plus).", "Drop files here or choose them (25 MB at most).");
    }

    // ---- Add --------------------------------------------------------------------------------------------------------------

    private async void OnAdd(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        IReadOnlyList<IStorageFile> chosen = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L("Ajouter au dossier", "Add to the customer's file"),
            AllowMultiple = true,
        });
        await AddAsync(chosen);
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        Drop.Classes.Remove("over");
        if (!CanAdd || _busy) return;
        await AddAsync([.. (e.DataTransfer.TryGetFiles() ?? []).OfType<IStorageFile>()]);
    }

    /// <summary>The post checks size and type again; this check only avoids a send bound to be refused (the post's bounds).</summary>
    private async Task AddAsync(IReadOnlyList<IStorageFile> chosen)
    {
        if (chosen.Count == 0 || _loaded is not { Member: var member }) return;
        List<string> refused = [];
        int added = 0;
        long max = MaxUploadBytes;
        _busy = true;
        ShowState();
        try
        {
            foreach (IStorageFile chosenFile in chosen.Take(50))
            {
                if (!CustomerFiles.Accepts(_limits, chosenFile.Name))
                {
                    refused.Add(L($"{chosenFile.Name} : type de fichier non admis", $"{chosenFile.Name}: file type not allowed"));
                    continue;
                }
                try
                {
                    // The size is checked before reading, then during the read: a large file is never loaded whole.
                    if ((await chosenFile.GetBasicPropertiesAsync()).Size is ulong size && size > (ulong)max)
                    {
                        refused.Add(L($"{chosenFile.Name} : vide ou de plus de 25 Mo", $"{chosenFile.Name}: empty or larger than 25 MB"));
                        continue;
                    }
                    await using Stream stream = await chosenFile.OpenReadAsync();
                    using MemoryStream content = new();
                    byte[] buffer = new byte[81920];
                    int read;
                    while (content.Length <= max && (read = await stream.ReadAsync(buffer, _lifetime.Token)) > 0) content.Write(buffer, 0, read);
                    if (content.Length == 0 || content.Length > max)
                    {
                        refused.Add(L($"{chosenFile.Name} : vide ou de plus de 25 Mo", $"{chosenFile.Name}: empty or larger than 25 MB"));
                        continue;
                    }
                    CustomerFile file = await _core.AddAsync(member, chosenFile.Name, content.ToArray());
                    added++;
                    if (_loaded?.Member != member) continue;
                    _files.Add(file);
                    if (file.Describing) _ = WaitDescriptionAsync(file);
                }
                catch (RpcException ex) when (!_lifetime.IsCancellationRequested)
                {
                    refused.Add(L($"{chosenFile.Name} : ", $"{chosenFile.Name}: ") + Screen.Explain(ex));
                }
                catch (IOException ex)
                {
                    refused.Add(L($"{chosenFile.Name} : ", $"{chosenFile.Name}: ") + ex.Message);
                }
            }
        }
        finally
        {
            _busy = false;
            Render();
        }
        if (refused.Count > 0) _say(string.Join(" ", refused), true);
        else if (added > 0) _say(added == 1 ? L("Fichier ajouté au dossier.", "File added to the customer's file.") : L($"{added} fichiers ajoutés au dossier.", $"{added} files added to the customer's file."), false);
    }

    /// <summary>The AI's description, awaited at the post; the row updates when it arrives, description or not.</summary>
    private async Task WaitDescriptionAsync(CustomerFile file)
    {
        if (!_waiting.Add(file.FileId)) return;
        CustomerFile result;
        try
        {
            result = await _core.AwaitDescriptionAsync(file.FileId);
        }
        catch (RpcException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }
        catch (RpcException)
        {
            result = file;
        }
        finally
        {
            _waiting.Remove(file.FileId);
        }
        int index = _files.FindIndex(f => f.FileId == result.FileId);
        if (index < 0) return;
        CustomerFile settled = result.Clone();
        settled.Describing = false;
        _files[index] = settled;
        Render();
    }

    // ---- Open, edit -------------------------------------------------------------------------------------------------------

    private async void OnOpen(object? sender, RoutedEventArgs e) => await OpenAsync();

    private async void OnFileActivated(object? sender, TappedEventArgs e) => await OpenAsync();

    /// <summary>Read at the post in chunks (<c>ReadFile</c>), copied to a temporary folder, then opened by the system.</summary>
    private async Task OpenAsync()
    {
        if (Selected is not { } file || _busy || TopLevel.GetTopLevel(this) is not { } top) return;
        _busy = true;
        ShowState();
        try
        {
            CustomerFileContent content = await CustomerFiles.ReadAsync(Screen, file.FileId, _lifetime.Token);
            string name = content.FileName.Length > 0 ? content.FileName : file.FileName;
            string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "stilldeep-animalerie", file.FileId)).FullName;
            string path = Path.Combine(folder, SafeName(name));
            await File.WriteAllBytesAsync(path, content.Content.ToArray(), _lifetime.Token);
            if (!await top.Launcher.LaunchFileInfoAsync(new FileInfo(path)))
            {
                _say(L($"Aucune application n'ouvre {name}.", $"No application opens {name}."), true);
            }
        }
        catch (RpcException ex) when (!_lifetime.IsCancellationRequested)
        {
            _say(Screen.Explain(ex), true);
        }
        catch (IOException ex)
        {
            _say(ex.Message, true);
        }
        finally
        {
            _busy = false;
            ShowState();
        }
    }

    /// <summary>The original name, without folder or any character the system refuses.</summary>
    private static string SafeName(string name)
    {
        string bare = Path.GetFileName(name);
        foreach (char invalid in Path.GetInvalidFileNameChars()) bare = bare.Replace(invalid, '_');
        return bare.Length == 0 ? "fichier" : bare;
    }

    private async void OnEdit(object? sender, RoutedEventArgs e)
    {
        if (Selected is not { } file || !CanAdd) return;
        CustomerFileChangeRequest? change = await FileEditDialog.ShowAsync(Context, file, _limits);
        if (change is null) return;
        try
        {
            CustomerFile changed = await _core.ChangeAsync(change);
            int index = _files.FindIndex(f => f.FileId == changed.FileId);
            if (index >= 0) _files[index] = changed;
            Render();
        }
        catch (RpcException ex) when (!_lifetime.IsCancellationRequested)
        {
            _say(Screen.Explain(ex), true);
        }
    }

    private string SizeOf(long bytes) => bytes switch
    {
        < 1024 => string.Create(Lang.Culture, $"{bytes} {L("o", "B")}"),
        < 1024 * 1024 => string.Create(Lang.Culture, $"{bytes / 1024} {L("Ko", "KB")}"),
        _ => string.Create(Lang.Culture, $"{bytes / (1024 * 1024)} {L("Mo", "MB")}"),
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
        }
        base.Dispose(disposing);
    }
}
