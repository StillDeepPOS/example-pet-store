using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Dialogs;

/// <summary>
/// Every call the dialog that answers an extension's question (<see cref="InteractionChoiceDialog"/>) makes to the POS core.
/// No display code here.
/// </summary>
public sealed class InteractionChoiceCore(PostScreen screen)
{
    /// <summary>Documents of the type the question searches (a pet, for instance) matching the typed text.</summary>
    public async Task<ListDocumentsResponse> SearchDocumentsAsync(string typeCode, string text, int limit)
        => await screen.Client.Document.ListDocumentsAsync(new ListDocumentsRequest { TypeCode = typeCode, Search = text, Limit = limit });
}
