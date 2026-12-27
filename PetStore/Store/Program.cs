using StillDeep.Examples.PetStore.Shell;

namespace StillDeep.Examples.PetStore.Store;

public static class Program
{
    // STA, like every Avalonia program: on Windows, the clipboard, drag and drop and the system printer
    // (StillDeep.Pos.Devices.Windows) require it from the UI thread; elsewhere the attribute changes nothing.
    [STAThread]
    public static int Main(string[] args) => PetStoreApp.Run(args);
}
