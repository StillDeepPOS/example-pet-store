using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// A rental's deposit: the contract's security, outside the total (rental.proto). The cashier takes it separately at
/// rental time: the notice and the cart line say so, in French and English, at the amount read on the line.
/// </summary>
public sealed class RentalDepositTests
{
    private static string Money(Money m) => string.Create(CultureInfo.InvariantCulture, $"{m.Cents / 100m:0.00} $");

    private static CartLine Rented(long deposit) => new()
    {
        LineId = Guid.NewGuid().ToString(),
        RentalDueAt = Timestamp.FromDateTime(new DateTime(2026, 12, 18, 22, 42, 0, DateTimeKind.Utc)),
        RentalDeposit = new Money { Cents = deposit, CurrencyCode = "CAD" },
    };

    [Fact]
    public void A_rental_with_a_deposit_says_to_take_it_aside_in_both_languages()
    {
        Cart cart = new() { Lines = { new CartLine { LineId = "a" }, Rented(2000) } };

        Assert.Equal("Prenez 20.00 $ de dépôt à part : il n'entre pas dans le total.", RentalDeposit.TakeAside(cart, Lang.French, Money));
        Assert.Equal("Take 20.00 $ of deposit aside: it is not in the total.", RentalDeposit.TakeAside(cart, Lang.English, Money));
        Assert.Equal("Dépôt 20.00 $ à part", RentalDeposit.OnLine(cart.Lines[1], Lang.French, Money));
        Assert.Equal("Deposit 20.00 $ aside", RentalDeposit.OnLine(cart.Lines[1], Lang.English, Money));
    }

    [Fact]
    public void No_deposit_no_notice_and_nothing_on_the_line()
    {
        Cart cart = new() { Lines = { Rented(2500), Rented(0) } };
        Assert.Null(RentalDeposit.TakeAside(cart, Lang.French, Money));
        Assert.Null(RentalDeposit.OnLine(cart.Lines[1], Lang.English, Money));
        Assert.Null(RentalDeposit.OnLine(new CartLine { LineId = "b" }, Lang.French, Money));
        Assert.Null(RentalDeposit.TakeAside(null, Lang.French, Money));
    }

}
