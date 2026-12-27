using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;

namespace SimplePetStore.Forms;

/// <summary>
/// A print of a post without printer (demo): the pages as the paper would show them, in a window that closes by itself
/// after 10 seconds. Nothing is kept.
/// </summary>
[SignedInPage]
public sealed class PrintPreviewWindow : Form
{
    private readonly System.Windows.Forms.Timer _closeLater = new() { Interval = 10_000 };

    public PrintPreviewWindow(PrintPreview print)
    {
        ArgumentNullException.ThrowIfNull(print);
        Text = print.Titles.TryGetValue(Lang.Culture.TwoLetterISOLanguageName, out string? title) ? title : print.Title;
        Width = 420;
        Height = 700;
        FlowLayoutPanel pages = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        foreach (PrintingPreviewPage page in print.Pages)
        {
            using MemoryStream png = new(page.Png.ToByteArray());
            Image image = Image.FromStream(png);
            pages.Controls.Add(new PictureBox { Image = new Bitmap(image), SizeMode = PictureBoxSizeMode.AutoSize });
            image.Dispose();
        }
        Controls.Add(pages);
        _closeLater.Tick += (_, _) => Close();
        _closeLater.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _closeLater.Dispose();
        base.Dispose(disposing);
    }
}
