using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>A page of <c>pets.sale_list</c>: its animals and the cursor of the next one (null at the end).</summary>
public sealed record PetPage(IReadOnlyList<PetView> Pets, Guid? Next);

/// <summary>
/// Re-read of the animal opened in the Adoption record. The gallery is re-read only from its first page; an animal that came
/// through « Afficher la suite » is re-read from its page's cursor (kept on opening), without keeping all the pages in
/// memory. A few pages at most: animals added in the meantime can push it further.
/// </summary>
public static class PetPages
{
    /// <summary>Maximum pages read to find the animal again from its page's cursor.</summary>
    public const int MaxPages = 4;

    /// <summary>
    /// The animal <paramref name="id"/> as the server gives it now: in <paramref name="first"/> (first page re-read), otherwise
    /// from <paramref name="pageAfter"/> (cursor of the page where it was read; null if it came from the first). Null if it is
    /// no longer up for adoption.
    /// </summary>
    public static async Task<PetView?> ReadAgainAsync(Guid id, Guid? pageAfter, PetPage first, Func<Guid?, Task<PetPage>> page)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(page);
        if (first.Pets.FirstOrDefault(p => p.Id == id) is { } onFirst) return onFirst;
        if (pageAfter is not { } cursor) return null;
        Guid? next = cursor;
        for (int read = 0; read < MaxPages && next is { } after; read++)
        {
            PetPage current = await page(after).ConfigureAwait(false);
            if (current.Pets.FirstOrDefault(p => p.Id == id) is { } found) return found;
            next = current.Next;
        }
        return null;
    }
}
