using SimplePetStore.Forms;

namespace SimplePetStore.Store;

internal static class Program
{
    /// <summary>
    /// The store register. Settings (post id, server address, label, printer) are in pos.json next to the executable.
    /// <c>--lang en</c> shows the screens in English.
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        Lang.Use(args);
        ApplicationConfiguration.Initialize();
        Application.Run(new PostWindow(Lang.T("Boutique", "Store"), post => new StoreView(post)));
    }
}
