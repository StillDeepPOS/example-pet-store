using Google.Protobuf;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the customer's Files tab (<see cref="CustomerFilesTab"/>) makes to the POS core. No display code here. Each
/// call stops with <paramref name="lifetime"/>, the tab's lifetime: a closed tab waits for nothing.
/// </summary>
public sealed class CustomerFilesCore(PostScreen screen, CancellationToken lifetime)
{
    /// <summary>The customer's files matching the search, and the post's limits (size, kinds).</summary>
    public async Task<CustomerFilesResponse> FilesAsync(Guid memberId, string search)
        => await screen.Client.CustomerFile.ListFilesAsync(new CustomerFilesRequest
        {
            MemberId = ContractIds.Text(memberId),
            FreeText = search,
        }, cancellationToken: lifetime);

    /// <summary>Adds a file to the customer's record; its description is written later by the assistant.</summary>
    public async Task<CustomerFile> AddAsync(Guid memberId, string fileName, byte[] content)
        => await screen.Client.CustomerFile.AddFileAsync(new CustomerFileAddRequest
        {
            MemberId = ContractIds.Text(memberId),
            FileName = fileName,
            Content = ByteString.CopyFrom(content),
        }, cancellationToken: lifetime);

    /// <summary>Waits for the description of a file just added.</summary>
    public async Task<CustomerFile> AwaitDescriptionAsync(string fileId)
        => await screen.Client.CustomerFile.AwaitFileDescriptionAsync(new CustomerFileAwaitRequest { FileId = fileId }, cancellationToken: lifetime);

    /// <summary>Renames, describes or deletes a file, as the edit dialog asked.</summary>
    public async Task<CustomerFile> ChangeAsync(CustomerFileChangeRequest change)
        => await screen.Client.CustomerFile.ChangeFileAsync(change, cancellationToken: lifetime);
}
