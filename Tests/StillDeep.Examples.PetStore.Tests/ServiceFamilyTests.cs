using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>Salon schedule and walks schedule: each bookable service goes into only one of the two.</summary>
public sealed class ServiceFamilyTests
{
    [Theory]
    [InlineData("Promenade", ServiceFamily.Walks)]
    [InlineData("Dog walking", ServiceFamily.Walks)]
    [InlineData(" promenade ", ServiceFamily.Walks)]
    [InlineData("Toilettage", ServiceFamily.Grooming)]
    [InlineData("Grooming", ServiceFamily.Grooming)]
    [InlineData("", ServiceFamily.Grooming)]
    public void A_service_belongs_to_exactly_one_schedule(string category, ServiceFamily expected)
    {
        Product service = new() { ProductId = "1", CategoryName = category };

        Assert.True(expected.Holds(service));
        Assert.False((expected == ServiceFamily.Walks ? ServiceFamily.Grooming : ServiceFamily.Walks).Holds(service));
    }
}
