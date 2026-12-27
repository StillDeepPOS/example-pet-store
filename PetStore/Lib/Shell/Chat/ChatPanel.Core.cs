using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Chat;

/// <summary>
/// Every call the chat panel (<see cref="ChatPanel"/>) makes to the POS core: colleagues, conversations and the assistant.
/// No display code here. New messages arrive through the post's chat feed (<c>PostScreen.Chat</c>), not through these calls.
/// </summary>
public sealed class ChatCore(PostScreen screen)
{
    /// <summary>Colleagues the employee can write to.</summary>
    public async Task<IEnumerable<ChatContact>> ColleaguesAsync()
        => (await screen.Client.Chat.ListContactsAsync(new ChatListContactsRequest())).Contacts;

    /// <summary>The messages exchanged with one colleague.</summary>
    public async Task<ChatGetConversationResponse> ConversationAsync(long peerUserId)
        => await screen.Client.Chat.GetConversationAsync(new ChatGetConversationRequest { PeerUserId = ContractIds.Text(peerUserId) });

    /// <summary>Sends a message to a colleague, with the products it points to.</summary>
    public async Task<ChatMessage> SendAsync(long peerUserId, string text, IEnumerable<string> productIds)
    {
        ChatSendMessageRequest message = new() { PeerUserId = ContractIds.Text(peerUserId), Body = text };
        message.ProductIds.AddRange(productIds);
        return await screen.Client.Chat.SendMessageAsync(message);
    }

    /// <summary>Where a shared report opens now: the server corrects the sender's address, or refuses the report.</summary>
    public async Task<string> ReportAddressAsync(ChatReport report)
        => (await screen.Client.Chat.OpenReportAsync(new ChatOpenReportRequest { Address = report.Address })).Address;

    /// <summary>Asks the assistant; its answer arrives through the chat feed.</summary>
    public async Task AskAssistantAsync(ChatAskAiRequest ask)
    {
        await screen.Client.Chat.AskAiAsync(ask);
        await screen.RefreshChatAsync();
    }

    /// <summary>Stops the assistant's answer.</summary>
    public async Task StopAssistantAsync()
    {
        await screen.Client.Chat.CancelAiAsync(new ChatCancelAiRequest());
        await screen.RefreshChatAsync();
    }

    /// <summary>Ends the conversation with the assistant: the next question starts a new topic.</summary>
    public async Task NewAssistantTopicAsync()
    {
        await screen.Client.Chat.EndAiConversationAsync(new ChatEndAiConversationRequest());
        await screen.Chat.RefreshAsync();
    }
}
