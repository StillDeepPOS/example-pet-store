using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// A rental return, once recorded by the engine (ReturnRental): the deposit to give back and the late fees to put in the
/// cart are two separate follow-ups. The return stays done whatever happens to the fees; the deposit is always told; fees
/// not yet in the cart (add refused or postponed) stay offered until they get in. No amount is computed here: deposit
/// returned and fees are those of the rental returned by the engine.
/// </summary>
public sealed class RentalReturnStep(Rental returned)
{
    public Rental Rental { get; } = returned;

    /// <summary>Deposit given back to the customer, recorded on return; null without a deposit to give back.</summary>
    public Money? DepositBack => Rental.DepositRefunded is { Cents: > 0 } back ? back : null;

    /// <summary>The engine has late fees to bill, through their fee items (Rental.late_fee_due).</summary>
    public bool HasFees => Rental is { LateFee.Cents: > 0, LateFeeDue.Lines.Count: > 0 };

    /// <summary>Fee lines already in the cart, by their rank in Rental.late_fee_due: never added twice.</summary>
    private readonly HashSet<int> _added = [];

    /// <summary>All the fee lines are in the cart.</summary>
    public bool FeesCharged => HasFees && _added.Count == Rental.LateFeeDue.Lines.Count;

    /// <summary>Fees are still waiting for the cart: « Ajouter les frais » stays offered.</summary>
    public bool FeesPending => HasFees && !FeesCharged;

    /// <summary>
    /// Puts in the cart the fee lines not there yet, one by one, through <paramref name="add"/> (true if the line got in). At
    /// the first refusal or give-up, stops: the lines already in stay counted, a new try only takes the others. True when all
    /// the fees are in the cart.
    /// </summary>
    public async Task<bool> ChargeAsync(Func<RentalLateFeeLine, Task<bool>> add)
    {
        ArgumentNullException.ThrowIfNull(add);
        if (!HasFees) return true;
        for (int i = 0; i < Rental.LateFeeDue.Lines.Count; i++)
        {
            if (_added.Contains(i)) continue;
            if (!await add(Rental.LateFeeDue.Lines[i]).ConfigureAwait(true)) return false;
            _added.Add(i);
        }
        return true;
    }

    /// <summary>What the employee must know about the return: the deposit to give back first, then the state of the fees.</summary>
    public string Message(Lang lang, Func<Money, string> money)
    {
        ArgumentNullException.ThrowIfNull(lang);
        ArgumentNullException.ThrowIfNull(money);
        // Two returns on screen may carry the same item: the customer tells them apart.
        string item = Rental.MemberDisplayName.Length > 0 ? $"{ItemText.Name(Rental.ProductName)}, {Rental.MemberDisplayName}" : ItemText.Name(Rental.ProductName);
        string text = lang.L($"Retour enregistré : {item}.", $"Return recorded: {item}.");
        if (DepositBack is { } back)
        {
            text += lang.L($" Rendez {money(back)} de dépôt au client.", $" Give {money(back)} of deposit back to the customer.");
        }
        if (HasFees)
        {
            string fee = money(Rental.LateFee);
            text += FeesCharged
                ? lang.L($" Frais de retard de {fee} ajoutés à la vente.", $" Late fee of {fee} added to the sale.")
                : lang.L($" Frais de retard de {fee} pas encore dans la vente.", $" Late fee of {fee} not in the sale yet.");
        }
        return text;
    }

    /// <summary>
    /// The cashier said the deposit was given back (« Dépôt rendu »): kept apart from the fees. A fee add that fails afterwards
    /// does not ask again to give the deposit back.
    /// </summary>
    public bool DepositGiven { get; private set; }

    public void GaveDeposit() => DepositGiven = true;

    /// <summary>
    /// Question asked before the fees switch the screen to the cart (phone, tablet): the deposit is given back first, while the
    /// instruction is still on screen. Null without a deposit to give back: the fees go in without a question.
    /// </summary>
    public string? DepositFirst(Lang lang, Func<Money, string> money)
    {
        ArgumentNullException.ThrowIfNull(lang);
        ArgumentNullException.ThrowIfNull(money);
        return DepositBack is { } back && FeesPending && !DepositGiven
            ? lang.L($"Rendez d'abord {money(back)} de dépôt au client. Les frais de retard de {money(Rental.LateFee)} entrent ensuite dans la vente.",
                $"First give {money(back)} of deposit back to the customer. The late fee of {money(Rental.LateFee)} then goes into the sale.")
            : null;
    }
}

/// <summary>
/// Returns of the tab's session: each return whose fees are not in the cart yet stays on screen with its « Ajouter les
/// frais » (a following return does not erase it), and the last return stays for its deposit to give back. The cashier has
/// nothing to settle before returning the next rental.
/// </summary>
public sealed class RentalReturns
{
    private readonly List<RentalReturnStep> _steps = [];

    public RentalReturnStep Add(Rental returned)
    {
        ArgumentNullException.ThrowIfNull(returned);
        RentalReturnStep step = new(returned);
        _steps.RemoveAll(s => !s.FeesPending);
        _steps.Add(step);
        return step;
    }

    /// <summary>On screen: the returns with fees pending, then the last return, from most recent to oldest.</summary>
    public IReadOnlyList<RentalReturnStep> Shown
        => [.. _steps.Where((s, i) => s.FeesPending || i == _steps.Count - 1).Reverse()];
}