using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// A rental's return, its fees and its deposit are three separate steps:
/// the deposit is always told, the fees stay offered until they are in the sale.
/// </summary>
public sealed class RentalReturnTests
{
    private static string Money(Money m) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{m.Cents / 100m:0.00} $");

    private static Rental Late(long depositBack, long fee, int lines = 1)
    {
        Rental rental = new()
        {
            RentalId = Guid.NewGuid().ToString(),
            ProductName = "Cage de transport",
            MemberDisplayName = $"Client {depositBack}",
            Status = "returned",
            Deposit = new Money { Cents = 2000, CurrencyCode = "CAD" },
            DepositRefunded = new Money { Cents = depositBack, CurrencyCode = "CAD" },
            LateFee = new Money { Cents = fee, CurrencyCode = "CAD" },
            LateFeeDue = new RentalLateFee(),
        };
        for (int i = 0; fee > 0 && i < lines; i++) rental.LateFeeDue.Lines.Add(new RentalLateFeeLine { ProductId = (77 + i).ToString(System.Globalization.CultureInfo.InvariantCulture), Quantity = new Quantity { MilliUnits = 2000 } });
        return rental;
    }

    [Fact]
    public async Task A_late_return_keeps_its_deposit_instruction_when_the_fees_do_not_reach_the_cart()
    {
        RentalReturnStep step = new(Late(depositBack: 1500, fee: 800));

        Assert.True(step.FeesPending);
        string message = step.Message(Lang.French, Money);
        Assert.Contains("Rendez 15.00 $ de dépôt", message, StringComparison.Ordinal);
        Assert.Contains("pas encore dans la vente", message, StringComparison.Ordinal);
        Assert.NotNull(step.DepositFirst(Lang.French, Money));

        Assert.True(await step.ChargeAsync(_ => Task.FromResult(true)));
        Assert.False(step.FeesPending);
        message = step.Message(Lang.English, Money);
        Assert.Contains("Give 15.00 $ of deposit back", message, StringComparison.Ordinal);
        Assert.Contains("added to the sale", message, StringComparison.Ordinal);
        Assert.Null(step.DepositFirst(Lang.English, Money));
    }

    [Fact]
    public void A_return_on_time_has_no_fee_step_and_still_says_the_deposit()
    {
        RentalReturnStep step = new(Late(depositBack: 2000, fee: 0));
        Assert.False(step.HasFees);
        Assert.False(step.FeesPending);
        Assert.Null(step.DepositFirst(Lang.French, Money));
        Assert.Contains("Rendez 20.00 $ de dépôt", step.Message(Lang.French, Money), StringComparison.Ordinal);
    }

    /// <summary>
    /// Two fee lines, the second refused. The retry takes only the second: the
    /// first is never charged twice.
    /// </summary>
    [Fact]
    public async Task A_retry_adds_only_the_fee_lines_not_yet_in_the_cart()
    {
        RentalReturnStep step = new(Late(depositBack: 0, fee: 1600, lines: 2));
        List<string> billed = [];
        bool refuseSecond = true;
        Task<bool> Add(RentalLateFeeLine line)
        {
            if (line.ProductId == "78" && refuseSecond) return Task.FromResult(false);
            billed.Add(line.ProductId);
            return Task.FromResult(true);
        }

        Assert.False(await step.ChargeAsync(Add));
        Assert.True(step.FeesPending);
        refuseSecond = false;
        Assert.True(await step.ChargeAsync(Add));
        Assert.False(step.FeesPending);
        Assert.Equal(["77", "78"], billed);
        Assert.True(await step.ChargeAsync(Add));
        Assert.Equal(2, billed.Count);
    }

    /// <summary>
    /// Two returns with fees, « Plus tard » on the first. The second return does not erase it:
    /// both fees stay on screen, each with its « Ajouter les frais ».
    /// </summary>
    [Fact]
    public async Task A_second_return_keeps_the_fees_of_the_first_one_waiting()
    {
        RentalReturns returns = new();
        RentalReturnStep first = returns.Add(Late(depositBack: 2000, fee: 800));
        RentalReturnStep second = returns.Add(Late(depositBack: 0, fee: 500));
        Assert.Equal([second, first], returns.Shown);
        Assert.NotEqual(first.Message(Lang.French, Money), second.Message(Lang.French, Money));

        Assert.True(await second.ChargeAsync(_ => Task.FromResult(true)));
        Assert.Equal([second, first], returns.Shown);
        RentalReturnStep third = returns.Add(Late(depositBack: 1000, fee: 0));
        Assert.Equal([third, first], returns.Shown);

        Assert.True(await first.ChargeAsync(_ => Task.FromResult(true)));
        Assert.Equal([third], returns.Shown);
    }

}