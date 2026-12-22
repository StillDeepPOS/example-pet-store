namespace StillDeep.Examples.PetStore.Shell;

/// <summary>
/// Turns of the catalogue searches: only the answer of the last search sent fills the shop window. A scan that shows its own
/// choices (several items for a name) closes the turn: a search of the input already sent no longer overwrites them.
/// </summary>
internal sealed class SearchTurns
{
    private int _current;

    /// <summary>A search goes out: its turn number.</summary>
    public int Begin() => ++_current;

    /// <summary>The answer of turn <paramref name="turn"/> may still fill the shop window.</summary>
    public bool IsCurrent(int turn) => turn == _current;

    /// <summary>The shop window comes from elsewhere (scan): any search in flight is stale.</summary>
    public void Invalidate() => _current++;
}
