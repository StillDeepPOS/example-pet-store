using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Defects seen in the 2026-11-08 screenshots: the « Activated carbon 500 g » tile wrapped the « g » alone onto a new line, and the
/// demo sign-in banner had an em dash.
/// </summary>
public sealed class ItemTextTests
{
    [Theory]
    [InlineData("Activated carbon 500 g", "Activated carbon 500 g")]
    [InlineData("Charbon actif 500 g", "Charbon actif 500 g")]
    [InlineData("Aquarium 125 gal", "Aquarium 125 gal")]
    [InlineData("Ampoule chauffante 100 W", "Ampoule chauffante 100 W")]
    [InlineData("Anti-algues 250 ml", "Anti-algues 250 ml")]
    [InlineData("Substrat de fibre de coco 8 l", "Substrat de fibre de coco 8 l")]
    [InlineData("Rabais 10 %", "Rabais 10 %")]
    [InlineData("Croquettes chien 12 kg", "Croquettes chien 12 kg")]
    public void A_number_and_its_unit_stay_on_the_same_line(string name, string shown)
        => Assert.Equal(shown, ItemText.Name(name));

    [Theory]
    [InlineData("Platy 2 grands", "Platy 2 grands")]
    [InlineData("Arc-en-ciel néon", "Arc-en-ciel néon")]
    [InlineData("Lot de 3 lampes", "Lot de 3 lampes")]
    public void Only_a_unit_right_after_a_number_is_glued(string name, string shown)
        => Assert.Equal(shown, ItemText.Name(name));

    [Fact]
    public void An_empty_name_stays_empty()
    {
        Assert.Equal(string.Empty, ItemText.Name(null));
        Assert.Equal(string.Empty, ItemText.Name(string.Empty));
    }

}
