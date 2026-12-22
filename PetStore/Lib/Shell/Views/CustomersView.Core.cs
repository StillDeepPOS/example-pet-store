using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using Timestamp = Google.Protobuf.WellKnownTypes.Timestamp;

namespace StillDeep.Examples.PetStore.Shell.Views;

/// <summary>
/// Every call the Customers tab (<see cref="CustomersView"/>) makes to the POS core. No display code here: the tab shows
/// what these methods return, and a refusal comes back as an <see cref="RpcException"/> that the tab puts into words.
/// </summary>
public sealed class CustomersCore(PostScreen screen)
{
    /// <summary>One customer file (<c>MemberService.GetMemberByNumber</c>); a missing file is a refusal.</summary>
    public async Task<Member> MemberAsync(string memberId)
        => await screen.Client.Member.GetMemberByNumberAsync(new GetMemberRequest { MemberId = memberId });

    /// <summary>One customer file; null when it no longer exists.</summary>
    public async Task<Member?> FindMemberAsync(string memberId)
    {
        try
        {
            return await screen.Client.Member.GetMemberByNumberAsync(new GetMemberRequest { MemberId = memberId });
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>Customers whose fields contain every typed word; empty text lists them all.</summary>
    public async Task<SearchMembersResponse> SearchAsync(string text, int pageSize)
        => await screen.Client.Member.SearchMembersAsync(new SearchMembersRequest
        {
            FreeText = text,
            Pagination = new Pagination { Page = 1, PageSize = pageSize },
        });

    /// <summary>Creates a customer file under an id chosen for this gesture: a resent request finds the file already made.</summary>
    public async Task<Member> CreateAsync(MemberForm form)
        => await screen.Client.Member.CreateMemberAsync(MemberRequests.Create(form, ContractIds.Text(Guid.CreateVersion7())));

    /// <summary>Sends only what was typed (<c>UpdateMember</c>); an erased field goes into <c>clear_fields</c>.</summary>
    public async Task<Member> UpdateAsync(Member member, MemberForm form)
        => await screen.Client.Member.UpdateMemberAsync(MemberRequests.Update(member, form));

    /// <summary>Issues a new loyalty card for the customer.</summary>
    public async Task<MemberCard> AssignCardAsync(string memberId)
        => await screen.Client.Member.AssignCardAsync(new AssignCardRequest { MemberId = memberId });

    /// <summary>One sale (<c>SalesService.GetTransaction</c>); null when it does not exist.</summary>
    public async Task<Transaction?> SaleAsync(Guid transactionId)
    {
        try
        {
            TransactionResponse read = await screen.Client.Sales.GetTransactionAsync(new GetTransactionRequest { TransactionId = ContractIds.Text(transactionId) });
            return read.Transaction;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>
    /// The customer's history, read together: purchases (first page), reservations, rentals, and appointments from one
    /// year before to one year after the post's clock (<c>SessionClockService.GetClock</c>).
    /// </summary>
    public async Task<CustomerHistory> HistoryAsync(Guid memberId, int purchasesPageSize)
    {
        string member = ContractIds.Text(memberId);
        SessionClock clock = await screen.Client.SessionClock.GetClockAsync(new SessionClockRequest());
        DateTime now = clock.UtcNow?.ToDateTime() ?? DateTime.UnixEpoch;
        Task<SearchTransactionsResponse> purchases = screen.Client.Sales.SearchTransactionsAsync(new SearchTransactionsRequest
        {
            MemberId = member,
            Pagination = new Pagination { Page = 1, PageSize = purchasesPageSize },
        }).ResponseAsync;
        Task<ListReservationsResponse> reservations = screen.Client.Sales.ListReservationsAsync(new ListReservationsRequest { MemberId = member }).ResponseAsync;
        Task<ListRentalsResponse> rentals = screen.Client.Rental.ListRentalsAsync(new ListRentalsRequest { MemberId = member, Scope = RentalScope.All }).ResponseAsync;
        Task<ListAppointmentsResponse> appointments = screen.Client.Appointment.ListAppointmentsAsync(new ListAppointmentsRequest
        {
            From = Timestamp.FromDateTime(now.AddYears(-1)),
            To = Timestamp.FromDateTime(now.AddYears(1)),
            MemberId = member,
            IncludeCancelled = true,
        }).ResponseAsync;
        await Task.WhenAll(purchases, reservations, rentals, appointments);
        return new CustomerHistory((await purchases).Items, (await reservations).Items, (await rentals).Items, (await appointments).Items);
    }

    /// <summary>Deactivates (with a reason) or reactivates a pet record.</summary>
    public async Task SetPetActiveAsync(Guid petId, bool active, string reason)
        => await screen.Client.Document.ChangeDocumentAsync(new ChangeDocumentRequest
        {
            DocumentId = ContractIds.Text(petId),
            Action = DocumentAction.SetActive,
            Active = active,
            Reason = reason,
        });

    /// <summary>Transfer: the other customer becomes the owner. Share: the other customer sees the pet too.</summary>
    public async Task GivePetAsync(Guid petId, Guid otherMemberId, bool transfer)
        => await screen.Client.Document.ChangeDocumentAsync(new ChangeDocumentRequest
        {
            DocumentId = ContractIds.Text(petId),
            Action = transfer ? DocumentAction.Transfer : DocumentAction.Share,
            MemberId = ContractIds.Text(otherMemberId),
        });

    /// <summary>Deletes a pet record; the core deactivates it instead when it was already sold.</summary>
    public async Task DeletePetAsync(Guid petId)
        => await screen.Client.Document.ChangeDocumentAsync(new ChangeDocumentRequest { DocumentId = ContractIds.Text(petId), Action = DocumentAction.Delete });

    /// <summary>The post's configuration: payment methods offered to refund a cancelled reservation.</summary>
    public async Task<PostConfig> PostConfigAsync()
        => await screen.Client.Config.GetPostConfigAsync(new GetPostConfigRequest());
}

/// <summary>What <see cref="CustomersCore.HistoryAsync"/> returns: the four lists of the customer's History tab.</summary>
public sealed record CustomerHistory(
    IReadOnlyList<TransactionSummary> Purchases,
    IReadOnlyList<Reservation> Reservations,
    IReadOnlyList<Rental> Rentals,
    IReadOnlyList<Appointment> Appointments);
