using System.Text.Json;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Cart shared by Sale and Adoption: an adoption line is recognised by its pets.sale quote and the animal's id,
/// never by its label; without a quote, the cart stays a plain list (no section).
/// </summary>
public sealed class CartAdoptionTests
{
    private static readonly Guid Rex = Guid.Parse("019a0000-0000-7000-8000-00000000a001");
    private static readonly Guid Other = Guid.Parse("019a0000-0000-7000-8000-00000000a002");

    private static CartLine Grooming(Guid pet, string name) => new()
    {
        LineId = "g", ProductId = "7", DisplayName = "Toilettage", SubjectDocumentId = pet.ToString(), SubjectLabel = name,
    };

    private static CartLine Adoption(Guid pet, string name)
    {
        PetSaleQuote quote = new(Guid.NewGuid(), 42, 42_500, "CAD",
            new PetSaleSnapshot(pet, name, "Chien", "Labrador", null, false, null, null, null, null, null, null));
        return new CartLine
        {
            LineId = "a", ProductId = "42", DisplayName = "Chien", SubjectDocumentId = pet.ToString(), SubjectLabel = name,
            PluginData = new PluginExtensions { Values = { [PetSaleQuote.ExtensionKey] = JsonSerializer.Serialize(quote, new JsonSerializerOptions(JsonSerializerDefaults.Web)) } },
        };
    }

    [Fact]
    public void Grooming_of_Rex_is_not_the_adoption_of_Rex()
    {
        Cart cart = new() { Lines = { Grooming(Rex, "Rex") } };
        Assert.False(CartAdoptions.IsAdoption(cart.Lines[0]));
        Assert.Null(CartAdoptions.AnimalOf(cart.Lines[0]));
        Assert.False(CartAdoptions.Holds(cart, Rex));
    }

    [Fact]
    public void Adoption_is_found_by_the_animal_id_not_by_the_name()
    {
        // Two animals with the same name: only the quote's one is in the sale.
        Cart cart = new() { Lines = { Adoption(Rex, "Rex"), Grooming(Other, "Rex") } };
        Assert.True(CartAdoptions.Holds(cart, Rex));
        Assert.False(CartAdoptions.Holds(cart, Other));
        Assert.Equal("Labrador", CartAdoptions.QuoteOf(cart.Lines[0])?.Snapshot.Breed);
    }

    [Fact]
    public void A_sale_without_the_animal_does_not_hold_it()
    {
        Cart sale = new() { Lines = { new CartLine { LineId = "l", ProductId = "9", DisplayName = "Litiere" }, Grooming(Rex, "Rex") } };
        Assert.False(CartAdoptions.Holds(sale, Rex));
        Assert.DoesNotContain(sale.Lines, CartAdoptions.IsAdoption);
    }

    [Fact]
    public void Unreadable_quote_falls_back_to_the_line_subject_id()
    {
        CartLine line = Grooming(Rex, "Rex");
        line.PluginData = new PluginExtensions { Values = { [PetSaleQuote.ExtensionKey] = "true" } };
        Assert.Equal(Rex, CartAdoptions.AnimalOf(line));
    }

}
