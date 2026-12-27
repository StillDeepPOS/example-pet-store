using StillDeep.Intelligence.Client;
using Member = StillDeep.Intelligence.Contracts.V1.Member;

namespace StillDeep.Examples.PetStore.Shell;

/// <summary>Customer chosen in a search: what the sale, the appointment and an animal's transfer ask of it.</summary>
public sealed record CustomerChoice(Guid Id, string DisplayName, string? Phone)
{
    /// <summary>Contract record: search result (<c>SearchMembers</c>) or full record (<c>GetMemberByNumber</c>).</summary>
    public static CustomerChoice From(Member member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return new(ContractIds.ToGuid(member.MemberId), member.DisplayName, string.IsNullOrWhiteSpace(member.Phone) ? null : member.Phone);
    }
}
