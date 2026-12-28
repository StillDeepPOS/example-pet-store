using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Ui;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>Bulk with or without a named unit: the dialog hands the typed decimals to the engine, which decides.</summary>
[Collection("Avalonia")]
public sealed class QuantityDialogTests
{
    [Theory]
    [InlineData("kg")]
    [InlineData("")]
    [InlineData(null)]
    public async Task A_decimal_quantity_goes_to_the_engineAsync(string? saleUnit)
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(PostDesignTests.Headless));
        decimal? typed = await session.Dispatch(async () =>
        {
            await using PostScreen screen = await PostScreen.OpenAsync(PostScreenTests.Post(), new PostScreenOptions { PostLabel = "Test" });
            await using SaleCart cart = SaleCart.Open(screen, autoFinalize: true);
            Window owner = new();
            owner.Show();
            QuantityDialog dialog = new(new PosContext(Lang.French, screen, cart), "Tissu", 1m, saleUnit);
            Task<decimal?> result = dialog.ShowDialog<decimal?>(owner);
            dialog.FindControl<TextBox>("Quantity")!.Text = "0,482";
            dialog.FindControl<DialogFooter>("Footer")!.FindControl<Button>("ConfirmButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await PostScreenTests.Eventually(() => result.IsCompleted);
            owner.Close();
            return await result;
        }, CancellationToken.None);

        Assert.Equal(0.482m, typed);
    }
}
