namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// Notices the post raises when the server link drops (<c>offline_selling_closed</c>, <c>offline_copy_late</c>,
/// <c>link_uncertain</c>): they say the server does not answer, so they go away when it answers again.
/// </summary>
public static class LinkNotices
{
    public static bool GoesWhenTheServerAnswers(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return code is "offline_selling_closed" or "offline_copy_late" or "link_uncertain";
    }
}
