using Google.Protobuf;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Customer record of the desktop post on the contract, over a simulated link like <see cref="PostScreenTests"/>: the typed form becomes
/// a creation or a partial update (a cleared field is emptied through <c>clear_fields</c>), a reservation's cancellation
/// goes at the preview's amount under a kept key and replays an extension's question, a record file
/// is read whole in chunks and the customers screen waits for reads of the CUSTOMERS profile. No engine runs.
/// </summary>
public sealed class CustomerRecordTests
{
    private const string Marie = "019a0000-0000-7000-8000-0000000f0001";
    private const string Reservation = "019a0000-0000-7000-8000-0000000c0042";

    private static Member Existing() => new()
    {
        MemberId = Marie,
        FirstName = "Marie",
        LastName = "Tremblay",
        Phone = "+15145550100",
        Email = "marie.tremblay@example.com",
        Notes = "Chien nerveux",
        Addresses =
        {
            new MemberAddress { Line1 = "12 rue des Pins", Line2 = "app. 3", City = "Sherbrooke", Region = "QC", PostalCode = "J1H 1A1", Country = "CA", IsPrimary = true },
        },
    };

    /// <summary>Phone and note cleared on screen: emptied through <c>clear_fields</c>; the email kept stays as is.</summary>
    [Fact]
    public void An_erased_field_is_cleared_and_the_rest_is_kept()
    {
        UpdateMemberRequest update = MemberRequests.Update(Existing(), new MemberForm(
            "Marie", "Tremblay-Roy", "  ", "marie.tremblay@example.com", "14 rue des Pins", "Sherbrooke", "J1H 1A2", string.Empty));

        Assert.Equal(Marie, update.MemberId);
        Assert.Equal("Tremblay-Roy", update.LastName);
        Assert.Collection(update.ClearFields, f => Assert.Equal("phone", f), f => Assert.Equal("notes", f));
        Assert.Empty(update.Phone);
        Assert.Empty(update.Notes);
        Assert.Equal("marie.tremblay@example.com", update.Email);
        Assert.Equal("14 rue des Pins", update.Address.Line1);
        Assert.Equal("app. 3", update.Address.Line2);
        Assert.Equal("QC", update.Address.Region);
        Assert.Equal("CA", update.Address.Country);
        Assert.Equal("J1H 1A2", update.Address.PostalCode);
    }

    /// <summary>A field already empty and left empty is not sent in <c>clear_fields</c>; without a city, the record's address stays.</summary>
    [Fact]
    public void An_empty_field_left_empty_clears_nothing()
    {
        Member existing = Existing();
        existing.Phone = string.Empty;
        UpdateMemberRequest update = MemberRequests.Update(existing, new MemberForm("Marie", "Tremblay", string.Empty, "marie@example.com", "12 rue des Pins", " ", string.Empty, "Chien nerveux"));

        Assert.Empty(update.ClearFields);
        Assert.Null(update.Address);
        Assert.Equal("marie@example.com", update.Email);
    }

    /// <summary>
    /// A first or last name the record had, cleared on screen, goes in <c>clear_fields</c> of the same <c>UpdateMember</c>, without
    /// also being given (INVALID_ARGUMENT); both cleared go as they are, and the post refuses (<c>name_required</c>).
    /// A name already empty and left empty is not cleared.
    /// </summary>
    [Fact]
    public void An_erased_name_is_cleared_by_the_update()
    {
        Member existing = Existing();

        UpdateMemberRequest first = MemberRequests.Update(existing, new MemberForm(" ", "Tremblay", string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty));
        Assert.Contains("first_name", first.ClearFields);
        Assert.Empty(first.FirstName);
        Assert.DoesNotContain("last_name", first.ClearFields);
        UpdateMemberRequest last = MemberRequests.Update(existing, new MemberForm("Marie", string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty));
        Assert.Contains("last_name", last.ClearFields);
        Assert.Empty(last.LastName);
        UpdateMemberRequest both = MemberRequests.Update(existing, new MemberForm(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty));
        Assert.Contains("first_name", both.ClearFields);
        Assert.Contains("last_name", both.ClearFields);
        UpdateMemberRequest kept = MemberRequests.Update(existing, new MemberForm("Marie", "Gagnon", string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty));
        Assert.DoesNotContain("first_name", kept.ClearFields);
        Assert.DoesNotContain("last_name", kept.ClearFields);
        existing.FirstName = string.Empty;
        Assert.DoesNotContain("first_name", MemberRequests.Update(existing, new MemberForm(string.Empty, "Tremblay", string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty)).ClearFields);
    }

    /// <summary>A creation goes under the identifier chosen by the screen; a first address takes the store's province and country.</summary>
    [Fact]
    public void A_new_record_carries_its_id_and_a_first_address()
    {
        CreateMemberRequest create = MemberRequests.Create(new MemberForm(" Luc ", "Gagnon", "819 555-0101", string.Empty, "3 chemin du Lac", "Magog", "J1X 1A1", string.Empty), Marie);

        Assert.Equal(Marie, create.MemberId);
        Assert.Equal("Luc", create.FirstName);
        Assert.Equal("819 555-0101", create.Phone);
        Assert.Equal("Magog", create.Address.City);
        Assert.Equal("QC", create.Address.Region);
        Assert.Equal("CA", create.Address.Country);
        Assert.Empty(create.Address.Line2);
    }

    /// <summary>
    /// The preview asks a question (cash rounding): it goes again with the answer; the cancellation goes at the preview's
    /// refund, with the answer already given, and its own question replays it under the same key.
    /// </summary>
    [Fact]
    public async Task The_cancellation_goes_at_the_previewed_refund_under_one_keyAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<CancelReservationRequest, ReservationCancellationResponse>(request => request.ExpectedRefund is null
                ? request.Answers.ContainsKey("rounding.ok")
                    ? new ReservationCancellationResponse { Refund = new Money { Cents = 1500 }, Kept = new Money { Cents = 1000 } }
                    : new ReservationCancellationResponse { Question = new Interaction { Code = "rounding.ok", Title = "Arrondir ?" } }
                : request.Answers.ContainsKey("receipt.print")
                    ? new ReservationCancellationResponse { Refund = new Money { Cents = 1500 }, Reservation = new Reservation { Status = "completed" } }
                    : new ReservationCancellationResponse { Question = new Interaction { Code = "receipt.print", Title = "Imprimer ?" } });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });
        List<string> asked = [];
        ReservationCancel cancel = new(screen, Reservation)
        {
            Ask = question =>
            {
                asked.Add(question.Code);
                return Task.FromResult<string?>("yes");
            },
        };

        ReservationCancellationResponse? preview = await cancel.PreviewAsync("cash", "Client ne vient plus");
        ReservationCancellationResponse? done = await cancel.CancelAsync();

        Assert.Equal(1500, preview!.Refund.Cents);
        Assert.Equal("completed", done!.Reservation.Status);
        Assert.Collection(asked, q => Assert.Equal("rounding.ok", q), q => Assert.Equal("receipt.print", q));
        List<CancelReservationRequest> sent = [.. link.Requests.OfType<CancelReservationRequest>()];
        Assert.Equal(4, sent.Count);
        Assert.All(sent, r => Assert.Equal(Reservation, r.TransactionId));
        Assert.All(sent, r => Assert.Equal("cash", r.RefundMethodCode));
        List<CancelReservationRequest> cancels = [.. sent.Where(r => r.ExpectedRefund is not null)];
        Assert.Equal(2, cancels.Count);
        Assert.All(cancels, r => Assert.Equal(1500, r.ExpectedRefund.Cents));
        Assert.All(cancels, r => Assert.Equal(cancel.IdempotencyKey, r.IdempotencyKey));
        Assert.All(cancels, r => Assert.Equal("yes", r.Answers["rounding.ok"]));
        Assert.Equal("yes", cancels[1].Answers["receipt.print"]);
    }

    /// <summary>The employee gives up on the question: nothing is cancelled.</summary>
    [Fact]
    public async Task A_question_given_up_cancels_nothingAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<CancelReservationRequest, ReservationCancellationResponse>(_ => new ReservationCancellationResponse { Question = new Interaction { Code = "rounding.ok" } });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });
        ReservationCancel cancel = new(screen, Reservation);

        Assert.Null(await cancel.PreviewAsync(string.Empty, string.Empty));
        Assert.Null(cancel.Preview);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cancel.CancelAsync());
        Assert.Equal(1, link.Calls<CancelReservationRequest>());
    }

    /// <summary>A record file is read whole, chunk after chunk; its original name comes from the first.</summary>
    [Fact]
    public async Task A_file_is_read_whole_from_its_chunksAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post().Finite(
            new CustomerFileChunk { FileName = "rex-vaccins.pdf", ContentType = "application/pdf", TotalBytes = 5, Content = ByteString.CopyFrom(1, 2, 3) },
            new CustomerFileChunk { Content = ByteString.CopyFrom(4, 5) });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        CustomerFileContent content = await CustomerFiles.ReadAsync(screen, "019a0000-0000-7000-8000-0000000f0009");

        Assert.Equal("rex-vaccins.pdf", content.FileName);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, content.Content.ToArray());
        Assert.Equal("019a0000-0000-7000-8000-0000000f0009", Assert.Single(link.Requests.OfType<CustomerFileRequest>()).FileId);
    }

    /// <summary>The post's limits refuse early a type or size the server would refuse; when unknown, the server decides.</summary>
    [Fact]
    public void The_limits_of_the_post_refuse_early()
    {
        CustomerFileLimits limits = new() { MaxUploadBytes = 26_214_400, AcceptedExtensions = { ".jpg", ".pdf" } };

        Assert.True(CustomerFiles.Accepts(limits, "Rex.PDF"));
        Assert.False(CustomerFiles.Accepts(limits, "script.exe"));
        Assert.False(CustomerFiles.Accepts(limits, "sans-extension"));
        Assert.True(CustomerFiles.TooLarge(limits, 26_214_401));
        Assert.False(CustomerFiles.TooLarge(limits, 26_214_400));
        Assert.True(CustomerFiles.Accepts(null, "script.exe"));
        Assert.False(CustomerFiles.TooLarge(null, long.MaxValue));
    }

    /// <summary>The customers screen waits for reads of the CUSTOMERS profile; the chosen customer and the receipt's purchase reach it.</summary>
    [Fact]
    public async Task The_customers_screen_expects_customer_readsAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post();
        link.Live<ScanFeed>(Task.CompletedTask,
            new ScanFeed { Read = new ScanResult { ScanId = "r1", Found = true, Type = ScanType.Receipt, MemberId = Marie, Receipt = new ScanReceipt { TransactionId = Reservation } } });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });
        List<ScanFeed> received = [];

        using (screen.ExpectCustomers(item =>
        {
            lock (received) received.Add(item);
            return Task.CompletedTask;
        }))
        {
            await PostScreenTests.Eventually(() =>
            {
                lock (received) return received.Count == 1;
            });
        }

        Assert.Equal(Marie, received[0].Read.MemberId);
        Assert.Equal(Reservation, received[0].Read.Receipt.TransactionId);
        ScanExpectRequest expected = Assert.IsType<ScanExpectRequest>(Assert.Single(link.Requests, r => r is ScanExpectRequest));
        Assert.Equal(ScanProfilePreset.Customers, expected.Preset);
        Assert.Equal(ScanExpectMode.Resolve, expected.Mode);
        Assert.Empty(expected.CartId);
    }
}
