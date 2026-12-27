using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// What the chat screens read from the shift's chat state (<see cref="PostScreen.Chat"/>, tracked by the library): the
/// employee's presence, their id, the role of their turns in the assistant conversation and what the screen shows of the
/// customer. No rule here: presence, rights, conversation and refusals come from the post.
/// </summary>
public static class PostChat
{
    /// <summary>The employee's turn in the assistant conversation (<c>ChatAiTurn.role</c>); the other one is the assistant's.</summary>
    public const string UserRole = "user";

    /// <summary>
    /// What the screen shows of the sale's customer (<c>ChatAskAiRequest.customer_fields</c>): the customer file shows the whole
    /// record, so the assistant may receive it; the server trims it to the employee's rights.
    /// </summary>
    public static IReadOnlyList<string> WholeCustomerFile { get; } = ["name", "contact", "cards", "history", "notes", "address"];

    /// <summary>The shift's employee is registered in the chat (presence returned by the post); an empty state is offline.</summary>
    public static bool IsOnline(ChatState? state) => state?.Presence is not null;

    /// <summary>Id of the registered employee; 0 offline.</summary>
    public static long Me(ChatState? state) => UserIdOf(state?.Presence?.UserId);

    /// <summary>
    /// A message its author edited: the event carries its new text and reports, dated by the edit. Its products and the time it
    /// was sent stay those already read.
    /// </summary>
    public static ChatMessage Edited(ChatMessage kept, ChatMessage changed)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(changed);
        ChatMessage edited = kept.Clone();
        edited.Body = changed.Body;
        edited.Reports.Clear();
        edited.Reports.Add(changed.Reports);
        edited.EditedAt = changed.EditedAt;
        return edited;
    }

    /// <summary>Id of an employee or of the assistant, an integer as text in the contract; 0 for any other text.</summary>
    public static long UserIdOf(string? userId) => ContractIds.TryLong(userId, out long id) ? id : 0;
}

/// <summary>
/// A reachable colleague or the assistant (<c>ChatContact</c>), as the list and the chips show it; its id read once (an
/// integer as text in the contract), its presence changed by the post's event.
/// </summary>
public sealed record ChatPeer(long UserId, string DisplayName, string Initials, bool IsAi, bool IsOnline)
{
    public static ChatPeer From(ChatContact contact)
    {
        ArgumentNullException.ThrowIfNull(contact);
        return new ChatPeer(PostChat.UserIdOf(contact.UserId), contact.DisplayName, contact.Initials, contact.IsAi, contact.IsOnline);
    }
}
