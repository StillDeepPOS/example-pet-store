using System.Globalization;
using StillDeep.Communication.Lib.Extensions;
using StillDeep.Pos.Lib;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>What the startup window says while the post opens: the step in words and, when it can be counted, its percentage.</summary>
public sealed record StartupStep(string Text, int? Percent)
{
    private const long Kilobyte = 1024;
    private const long Megabyte = 1024 * 1024;

    /// <summary>The step the post reports (<see cref="PosApplication.StartAsync(PosSettings, StillDeep.Pos.Lib.Devices.IPosDevices?, IProgress{PosStartupSync}?, CancellationToken)"/>).</summary>
    public static StartupStep Of(Lang lang, PosStartupSync sync)
    {
        ArgumentNullException.ThrowIfNull(lang);
        ArgumentNullException.ThrowIfNull(sync);
        return sync.State switch
        {
            PosStartupSyncState.Checking => new(lang.L("Vérification de la base du poste…", "Checking the register's database…"), null),
            PosStartupSyncState.Connecting => new(lang.L("Connexion au serveur…", "Connecting to the server…"), null),
            PosStartupSyncState.WaitingForServer => new(lang.L(
                $"{Count(sync.Remaining)} vente(s) en attente : le poste attend le serveur…",
                $"{Count(sync.Remaining)} sale(s) waiting: the register is waiting for the server…"), null),
            PosStartupSyncState.Delivering => new(lang.L(
                $"Envoi des ventes en attente au serveur : {Count(sync.Remaining)} restante(s)…",
                $"Sending the waiting sales to the server: {Count(sync.Remaining)} left…"), Share(sync.Delivered, sync.Delivered + sync.Remaining)),
            PosStartupSyncState.DownloadingExtension when sync.Download is { } download => Downloading(lang, download),
            PosStartupSyncState.LoadingExtensions => new(lang.L("Chargement des extensions…", "Loading the extensions…"), null),
            PosStartupSyncState.Offline => new(lang.L("Serveur injoignable : la caisse s'ouvre hors ligne…", "Server unreachable: the register opens offline…"), null),
            PosStartupSyncState.Failed => new(lang.L(
                "Le serveur tarde à recevoir les ventes : la caisse s'ouvre, l'envoi continue…",
                "The server is slow to take the sales: the register opens, sending goes on…"), null),
            PosStartupSyncState.DamagedNeedsServer => new(sync.Problem ?? lang.L("Base du poste endommagée : rétablissez la communication avec le serveur.",
                "The register's database is damaged: restore the link with the server."), null),
            _ => new(lang.L("Ouverture de la caisse…", "Opening the register…"), null),
        };
    }

    private static StartupStep Downloading(Lang lang, ExtensionDownload download)
    {
        string name = ExtensionName(lang, download.Code);
        string size = lang.L($"{Size(lang, download.ReceivedBytes)} sur {Size(lang, download.TotalBytes)}",
            $"{Size(lang, download.ReceivedBytes)} of {Size(lang, download.TotalBytes)}");
        return new(lang.L($"Téléchargement de l'extension {name} {download.Version} : {size}…",
            $"Downloading the {name} extension {download.Version}: {size}…"), Share(download.ReceivedBytes, download.TotalBytes));
    }

    /// <summary>The extensions this store is built on, by their name on the screens; any other by its code.</summary>
    private static string ExtensionName(Lang lang, string code) => code switch
    {
        "pets" => lang.L("Animaux", "Pets"),
        "cash_rounding" => lang.L("Arrondi du comptant", "Cash rounding"),
        _ => code,
    };

    private static int Share(long done, long total)
        => total <= 0 ? 0 : (int)Math.Clamp(done * 100 / total, 0, 100);

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>« 74,2 Mo » in French, « 74.2 MB » in English; under one megabyte, in kilobytes.</summary>
    private static string Size(Lang lang, long bytes)
    {
        (long unit, string fr, string en) = bytes >= Megabyte ? (Megabyte, "Mo", "MB") : (Kilobyte, "Ko", "KB");
        decimal value = Math.Round((decimal)bytes / unit, 1);
        return string.Create(lang.Culture, $"{value:0.#} {lang.L(fr, en)}");
    }
}
