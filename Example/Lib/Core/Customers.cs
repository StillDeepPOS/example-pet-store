using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace SimplePetStore.Core;

/// <summary>The store's customers (members): search by name, phone or email.</summary>
public sealed class Customers(StillDeepPost post)
{
    /// <summary>Customers matching <paramref name="text"/> (<c>MemberService.SearchMembers</c>), at most 50.</summary>
    public async Task<IReadOnlyList<Member>> SearchAsync(string text)
        => (await post.Client.Member.SearchMembersAsync(new SearchMembersRequest
        {
            FreeText = text,
            Pagination = new Pagination { Page = 1, PageSize = 50 },
        })).Items;

    /// <summary>The customer's pets: Pets records owned by or shared with the customer (<c>DocumentService.ListDocuments</c>).</summary>
    public async Task<IReadOnlyList<PetView>> PetsAsync(string memberId)
    {
        ListDocumentsResponse pets = await post.Client.Document.ListDocumentsAsync(new ListDocumentsRequest
        {
            TypeCode = PetsExtension.Pet,
            MemberId = memberId,
            Limit = 100,
        });
        return [.. pets.Documents.Select(PetView.From)];
    }
}
