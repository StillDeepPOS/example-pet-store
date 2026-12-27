namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Scan notices that the screen waiting for a badge (sign-in, shift opening, pause) already tells through its wait
/// (<see cref="PostScreen.ExpectBadges"/>: <c>ScanFeed.refused</c>, unknown badge): the post also raises the notice for the
/// other screens, and the shell does not repeat it while that screen is shown.
/// </summary>
public static class BadgeNotices
{
    /// <summary>Notice of a scan (<c>scan_*</c>); <c>scan_failed</c>, the host's keyboard scanner, does not go through the wait.</summary>
    public static bool ToldByWait(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return code.StartsWith("scan_", StringComparison.Ordinal) && code != "scan_failed";
    }
}
