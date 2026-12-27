using Avalonia.Styling;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// The post's theme (System, Light, Dark), kept on this machine in a small file, never in the database: each post has its
/// own. The choice applies right away and comes back at the next startup.
/// </summary>
public static class ThemeStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StillDeep", "Animalerie", "theme.txt");

    /// <summary>The kept choice; System when there is none (or it cannot be read).</summary>
    public static ThemeVariant Load()
    {
        try
        {
            return File.Exists(FilePath) ? Parse(File.ReadAllText(FilePath).Trim()) : ThemeVariant.Default;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ThemeVariant.Default;
        }
    }

    /// <summary>Keeps the choice; throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> if the file cannot be written.</summary>
    public static void Save(ThemeVariant variant)
    {
        ArgumentNullException.ThrowIfNull(variant);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, variant == ThemeVariant.Light ? "light" : variant == ThemeVariant.Dark ? "dark" : "system");
    }

    private static ThemeVariant Parse(string text) => text switch
    {
        "light" => ThemeVariant.Light,
        "dark" => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };
}
