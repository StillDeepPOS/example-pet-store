using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// A rental's deposit (CartLine.rental_deposit): the contract's guarantee, never a payment of the sale. The engine records
/// it on the contract and does not count it in the total; the cashier takes it separately at rental and returns it on
/// return (Rental.deposit_refunded). The screen tells the amount read on the line, computing nothing.
/// </summary>
public static class RentalDeposit
{
    /// <summary>The cart line's mention; null without a deposit.</summary>
    public static string? OnLine(CartLine line, Lang lang, Func<Money, string> money)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(lang);
        ArgumentNullException.ThrowIfNull(money);
        return line.RentalDeposit is { Cents: > 0 } deposit
            ? lang.L($"Dépôt {money(deposit)} à part", $"Deposit {money(deposit)} aside")
            : null;
    }

    /// <summary>
    /// Notice after a rental: the deposit of the cart's last rented line (lines come in their creation order), to take
    /// separately. Null when that line has no deposit.
    /// </summary>
    public static string? TakeAside(Cart? cart, Lang lang, Func<Money, string> money)
    {
        ArgumentNullException.ThrowIfNull(lang);
        ArgumentNullException.ThrowIfNull(money);
        return cart?.Lines.LastOrDefault(l => l.RentalDueAt is not null) is { RentalDeposit.Cents: > 0 } rented
            ? lang.L($"Prenez {money(rented.RentalDeposit)} de dépôt à part : il n'entre pas dans le total.",
                $"Take {money(rented.RentalDeposit)} of deposit aside: it is not in the total.")
            : null;
    }
}
