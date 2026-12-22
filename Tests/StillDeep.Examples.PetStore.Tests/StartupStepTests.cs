using StillDeep.Communication.Lib.Extensions;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Pos.Lib;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// What the startup window says while the post opens (<see cref="StartupStep"/>): every step in words, in both languages,
/// and a percentage only when the post can count it (extension download, sales sent).
/// </summary>
public sealed class StartupStepTests
{
    [Fact]
    public void An_extension_download_names_the_extension_its_size_and_how_far_it_is()
    {
        PosStartupSync sync = new(PosStartupSyncState.DownloadingExtension, 0, 0,
            Download: new ExtensionDownload("pets", "1.4.2", 74_448_896, 164_759_013));

        StartupStep french = StartupStep.Of(Lang.French, sync);
        StartupStep english = StartupStep.Of(Lang.English, sync);

        Assert.Equal("Téléchargement de l'extension Animaux 1.4.2 : 71 Mo sur 157,1 Mo…", french.Text);
        Assert.Equal("Downloading the Pets extension 1.4.2: 71 MB of 157.1 MB…", english.Text);
        Assert.Equal(45, french.Percent);
    }

    [Fact]
    public void A_small_package_is_told_in_kilobytes_and_an_unknown_extension_by_its_code()
    {
        StartupStep step = StartupStep.Of(Lang.French, new PosStartupSync(PosStartupSyncState.DownloadingExtension, 0, 0,
            Download: new ExtensionDownload("signature", "0.2.7", 28_501, 28_501)));

        Assert.Equal("Téléchargement de l'extension signature 0.2.7 : 27,8 Ko sur 27,8 Ko…", step.Text);
        Assert.Equal(100, step.Percent);
    }

    [Fact]
    public void Sales_sent_at_startup_count_down_and_steps_that_cannot_be_counted_have_no_percentage()
    {
        StartupStep delivering = StartupStep.Of(Lang.English, new PosStartupSync(PosStartupSyncState.Delivering, 3, 1));

        Assert.Equal("Sending the waiting sales to the server: 3 left…", delivering.Text);
        Assert.Equal(25, delivering.Percent);
        Assert.All(new[] { PosStartupSyncState.Checking, PosStartupSyncState.Connecting, PosStartupSyncState.LoadingExtensions, PosStartupSyncState.Done },
            state => Assert.Null(StartupStep.Of(Lang.French, new PosStartupSync(state, 0, 0)).Percent));
    }

    [Fact]
    public void Every_step_has_its_own_text_in_both_languages()
    {
        foreach (PosStartupSyncState state in Enum.GetValues<PosStartupSyncState>())
        {
            PosStartupSync sync = new(state, 2, 0, Download: new ExtensionDownload("pets", "1.0.0", 1, 2));
            string french = StartupStep.Of(Lang.French, sync).Text;
            string english = StartupStep.Of(Lang.English, sync).Text;

            Assert.False(string.IsNullOrWhiteSpace(french), state.ToString());
            Assert.NotEqual(french, english);
        }
    }
}
