using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the Devices tab (<see cref="DevicesView"/>) makes to the POS core: printers and barcode readers of this post.
/// No display code here. A refusal comes back as an <c>RpcException</c> that the tab puts into words.
/// </summary>
public sealed class DevicesCore(PostScreen screen)
{
    /// <summary>The post's print stations, their saved printer and the printers of this machine.</summary>
    public async Task<PrintingStationsResponse> PrintStationsAsync()
        => await screen.Client.Printing.ListPrintStationsAsync(new PrintingStationsRequest());

    /// <summary>Saves which printer a print station uses.</summary>
    public async Task SavePrinterAsync(PrintingBinding binding)
        => await screen.Client.Printing.SavePrintBindingAsync(new PrintingSaveBindingRequest { Binding = binding });

    /// <summary>Prints a test page on a station's printer.</summary>
    public async Task PrintTestPageAsync(PrintingBinding binding, string stationLabel)
        => await screen.Client.Printing.PrintTestPageAsync(new PrintingTestPageRequest { Binding = binding, StationLabel = stationLabel });

    /// <summary>Readers in service, ports of the machine and the post's rules, read again from the hardware.</summary>
    public async Task<ScanListReadersResponse> ReadersAsync()
        => await screen.Client.Scan.ListReadersAsync(new ScanListReadersRequest { Refresh = true });

    /// <summary>Saves the post's readers; the answer is the new list.</summary>
    public async Task<ScanListReadersResponse> SaveReadersAsync(IEnumerable<ScanReader> readers)
    {
        ScanSaveReadersRequest request = new();
        request.Readers.AddRange(readers);
        return await screen.Client.Scan.SaveReadersAsync(request);
    }
}
