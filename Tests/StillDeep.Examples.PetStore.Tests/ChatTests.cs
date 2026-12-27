using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;
using FakeLink = StillDeep.Examples.PetStore.Tests.PostScreenTests.FakeLink;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Chat and assistant on the contract, over a simulated link (<see cref="PostScreenTests.FakeLink"/>): following the shift's
/// chat (<see cref="PostScreen.Chat"/>, the library's follower: state read, Watch stream, reply re-read, pause re-read,
/// shift gone, permission refused), the product to attach
/// (<see cref="ChatProductSearch"/>) and the scanner's raw read (<see cref="PostScreen.ExpectRaw"/>). No engine
/// runs: the link returns what the contract promises. None of this proves the screen.
/// </summary>
public sealed class ChatTests
{
    private const string HeldShift = "019a0000-0000-7000-8000-0000000f0001";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private static SessionState Signed(long revision = 1, string shiftId = HeldShift) => new()
    {
        Revision = revision,
        User = new UserSummary { UserId = "12", Login = "marie", DisplayName = "Marie" },
        Permissions = { "chat.pos" },
        Shift = shiftId.Length == 0 ? null : new Shift { ShiftId = shiftId, Status = ShiftStatus.Open },
    };

    private static ChatState Online(bool thinking, params ChatAiTurn[] turns)
    {
        ChatState state = new()
        {
            Presence = new ChatPresence { UserId = "12", DisplayName = "Marie T.", CanAskAi = true },
            AiThinking = thinking,
            AiStatus = thinking ? "Chargement du modèle..." : string.Empty,
        };
        state.AiConversation.AddRange(turns);
        return state;
    }

    /// <summary>The event of an edited message carries neither its products nor the time it was sent: both stay on the screen.</summary>
    [Fact]
    public void An_edited_message_keeps_its_products_and_its_time()
    {
        Google.Protobuf.WellKnownTypes.Timestamp sent = new() { Seconds = 1_000 }, edit = new() { Seconds = 2_000 };
        ChatMessage kept = new() { MessageId = "m1", Body = "Encore de la litière ?", CreatedAt = sent, Products = { new Product { ProductId = "42" } }, Reports = { new ChatReport { Title = "Hier" } } };

        ChatMessage edited = PostChat.Edited(kept, new ChatMessage { MessageId = "m1", Body = "Encore de la litière fine ?", CreatedAt = edit, EditedAt = edit, Reports = { new ChatReport { Title = "Aujourd'hui" } } });

        Assert.Equal(("Encore de la litière fine ?", sent, edit), (edited.Body, edited.CreatedAt, edited.EditedAt));
        Assert.Equal("42", Assert.Single(edited.Products).ProductId);
        Assert.Equal("Aujourd'hui", Assert.Single(edited.Reports).Title);
        Assert.Equal("Encore de la litière ?", kept.Body);
    }

    private static Task<PostScreen> OpenAsync(FakeLink link)
        => PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

    /// <summary>
    /// Shift held: the chat state is read and the stream opens under this shift; each event arrives after the state took it
    /// (the assistant's notice), and a reply makes the conversation, kept by the post, be read again.
    /// </summary>
    [Fact]
    public async Task The_chat_of_the_shift_is_read_then_followedAsync()
    {
        int reads = 0;
        FakeLink link = PostScreenTests.Post()
            .Reply<SessionGetRequest, SessionState>(_ => Signed())
            .Reply<ChatGetStateRequest, ChatState>(_ => Interlocked.Increment(ref reads) == 1
                ? Online(thinking: true, new ChatAiTurn { Role = PostChat.UserRole, Content = "Prix du sac de 15 kg ?" })
                : Online(thinking: false,
                    new ChatAiTurn { Role = PostChat.UserRole, Content = "Prix du sac de 15 kg ?" },
                    new ChatAiTurn { Role = "assistant", Content = "**54,99 $**" }));
        TaskCompletionSource flowing = new(TaskCreationOptions.RunContinuationsAsynchronously);
        link.Live<ChatEvent>(flowing.Task,
            new ChatEvent { EventId = "m1", MessageArrived = new ChatMessageArrivedEvent { Message = new ChatMessage { MessageId = "019a0000-0000-7000-8000-0000000f00a1", SenderUserId = "40", Body = "Bonjour" } } },
            new ChatEvent { EventId = "p1", AiProgressed = new ChatAiProgressedEvent { Code = "model_loading", Detail = "Modèle en chargement..." } },
            new ChatEvent { EventId = "r1", AiReplied = new ChatAiRepliedEvent { Reply = new ChatAiReply { Ok = true, Content = "**54,99 $**" } } });

        await using PostScreen screen = await OpenAsync(link);
        ChatFeed feed = screen.Chat;
        List<string> seen = [];
        TaskCompletionSource replied = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable listening = feed.Listen(received =>
        {
            lock (seen)
            {
                seen.Add(received.PayloadCase == ChatEvent.PayloadOneofCase.AiProgressed ? "status:" + feed.Current.AiStatus : received.EventId);
            }
            if (received.PayloadCase == ChatEvent.PayloadOneofCase.AiReplied) replied.TrySetResult();
            return Task.CompletedTask;
        });

        await PostScreenTests.Eventually(() => PostChat.IsOnline(feed.Current));
        Assert.Equal(12, PostChat.Me(feed.Current));
        Assert.True(feed.Current.AiThinking);
        flowing.TrySetResult();
        await replied.Task.WaitAsync(Patience);

        string[] expected = ["m1", "status:Modèle en chargement...", "r1"];
        Assert.Equal(expected, seen);
        Assert.False(feed.Current.AiThinking);
        Assert.Equal(2, feed.Current.AiConversation.Count);
        Assert.Equal(2, reads);
        int watch = link.Requests.ToList().FindIndex(r => r is ChatWatchRequest);
        Assert.True(watch >= 0);
        Assert.Equal(HeldShift, link.Headers[watch].GetValue(IntelligenceClient.ShiftIdHeader));
        // The chat stream follows the language of the screen's events (SetSubscriberLocale): its add notices have it too.
        Assert.Equal(screen.Events.SubscriberId, ((ChatWatchRequest)link.Requests[watch]).SubscriberId);
    }

    /// <summary>The limits of files attached to a question come from the chat state (<c>ai_file_limits</c>), no longer from the host.</summary>
    [Fact]
    public async Task The_file_limits_come_with_the_chat_stateAsync()
    {
        FakeLink link = PostScreenTests.Post()
            .Reply<SessionGetRequest, SessionState>(_ => Signed())
            .Reply<ChatGetStateRequest, ChatState>(_ =>
            {
                ChatState state = Online(thinking: false);
                state.AiFileLimits = new ChatAiFileLimits { MaxFiles = 3, MaxBytes = 6291456 };
                return state;
            });

        await using PostScreen screen = await OpenAsync(link);
        ChatFeed feed = screen.Chat;

        await PostScreenTests.Eventually(() => PostChat.IsOnline(feed.Current));
        Assert.Equal(3, feed.Current.AiFileLimits.MaxFiles);
        Assert.Equal(6291456, feed.Current.AiFileLimits.MaxBytes);
    }

    /// <summary>Without a shift, the chat is offline: no state read, no stream opened (the contract would refuse them without x-shift-id).</summary>
    [Fact]
    public async Task Without_a_shift_the_chat_stays_offline_without_a_callAsync()
    {
        FakeLink link = PostScreenTests.Post()
            .Reply<SessionGetRequest, SessionState>(_ => Signed(shiftId: string.Empty))
            .Reply<ChatGetStateRequest, ChatState>(_ => Online(thinking: false));

        await using PostScreen screen = await OpenAsync(link);
        ChatFeed feed = screen.Chat;
        await feed.RefreshAsync();
        await Task.Delay(100);

        Assert.False(PostChat.IsOnline(feed.Current));
        Assert.Equal(0, PostChat.Me(feed.Current));
        Assert.Equal(0, link.Calls<ChatGetStateRequest>());
        Assert.Equal(0, link.Calls<ChatWatchRequest>());
    }

    /// <summary>A role without chat.pos: the post's refusal leaves the chat offline, with no re-read on a timer.</summary>
    [Fact]
    public async Task A_refused_right_keeps_the_chat_offline_until_the_session_changesAsync()
    {
        FakeLink link = PostScreenTests.Post()
            .Reply<SessionGetRequest, SessionState>(_ => Signed())
            .Reply<ChatGetStateRequest, ChatState>(_ => throw new RpcException(
                new Status(StatusCode.PermissionDenied, "Droit de chat manquant."), new Metadata { { Refusal.FailureCodeTrailer, "chat_permission_missing" } }));

        await using PostScreen screen = await OpenAsync(link);
        ChatFeed feed = screen.Chat;

        await PostScreenTests.Eventually(() => link.Calls<ChatGetStateRequest>() == 1);
        await Task.Delay(200);
        Assert.False(PostChat.IsOnline(feed.Current));
        Assert.Equal(1, link.Calls<ChatGetStateRequest>());
        Assert.Equal(1, link.Calls<ChatWatchRequest>());
    }

    /// <summary>
    /// The same shift pauses or resumes: the chat state is read again (another shift, or no shift, already reconnects the
    /// library's stream, which reads the state again).
    /// </summary>
    [Fact]
    public void Only_a_pause_or_a_resume_of_the_same_shift_rereads_the_chat()
    {
        Assert.True(PostScreen.RereadsChat((HeldShift, ShiftStatus.Open), (HeldShift, ShiftStatus.Paused)));
        Assert.True(PostScreen.RereadsChat((HeldShift, ShiftStatus.Paused), (HeldShift, ShiftStatus.Open)));
        Assert.False(PostScreen.RereadsChat((HeldShift, ShiftStatus.Open), (HeldShift, ShiftStatus.Open)));
        Assert.False(PostScreen.RereadsChat((string.Empty, ShiftStatus.Unspecified), (HeldShift, ShiftStatus.Open)));
        Assert.False(PostScreen.RereadsChat((HeldShift, ShiftStatus.Open), (string.Empty, ShiftStatus.Unspecified)));
    }

    /// <summary>
    /// The same shift pauses: the chat state is read again, without reconnecting its stream. Like the post, the session follower
    /// first returns the current state (otherwise the library would take this first state for a changed shift and reconnect).
    /// </summary>
    [Fact]
    public async Task A_pause_of_the_same_shift_rereads_the_chatAsync()
    {
        int reads = 0;
        FakeLink link = PostScreenTests.Post()
            .Reply<SessionGetRequest, SessionState>(_ => Signed())
            .Reply<ChatGetStateRequest, ChatState>(_ =>
            {
                Interlocked.Increment(ref reads);
                return Online(thinking: false);
            });
        SessionState paused = Signed(revision: 2);
        paused.Shift.Status = ShiftStatus.Paused;
        TaskCompletionSource pausing = new(TaskCreationOptions.RunContinuationsAsynchronously);
        link.Stepped<SessionState>((Task.CompletedTask, Signed()), (pausing.Task, paused));

        await using PostScreen screen = await OpenAsync(link);
        await PostScreenTests.Eventually(() => screen.Session.Current is not null);
        ChatFeed feed = screen.Chat;
        await PostScreenTests.Eventually(() => PostChat.IsOnline(feed.Current));
        // The chat stream and the event stream open first: a re-read at their opening does not count.
        await Task.Delay(300);
        int before = Volatile.Read(ref reads);
        int watches = link.Calls<ChatWatchRequest>();

        pausing.TrySetResult();
        await PostScreenTests.Eventually(() => Volatile.Read(ref reads) > before);
        // Same shift: the state is read again without reconnecting the chat stream.
        Assert.Equal(watches, link.Calls<ChatWatchRequest>());
    }

    /// <summary>The shift goes away (close, sign-out): the chat goes offline and the screen learns it.</summary>
    [Fact]
    public async Task The_chat_goes_offline_when_the_shift_leavesAsync()
    {
        FakeLink link = PostScreenTests.Post()
            .Reply<SessionGetRequest, SessionState>(_ => Signed())
            .Reply<ChatGetStateRequest, ChatState>(_ => Online(thinking: false));
        TaskCompletionSource closing = new(TaskCreationOptions.RunContinuationsAsynchronously);
        // Like the post, the session follower first returns the current state, then the change.
        link.Live<SessionState>(closing.Task, Signed(), Signed(revision: 2, shiftId: string.Empty));

        await using PostScreen screen = await OpenAsync(link);
        ChatFeed feed = screen.Chat;
        await PostScreenTests.Eventually(() => PostChat.IsOnline(feed.Current));

        closing.TrySetResult();
        await PostScreenTests.Eventually(() => !PostChat.IsOnline(feed.Current));
        Assert.Equal(0, PostChat.Me(feed.Current));
    }

    /// <summary>A contract contact keeps its full identifier; text that is not one counts as 0.</summary>
    [Fact]
    public void A_contact_keeps_its_integer_id()
    {
        ChatPeer peer = ChatPeer.From(new ChatContact { UserId = "2", DisplayName = "Assistant", Initials = "IA", IsAi = true, IsOnline = true });
        Assert.Equal(new ChatPeer(2, "Assistant", "IA", true, true), peer);
        Assert.Equal(0, PostChat.UserIdOf("abc"));
        Assert.Equal(0, PostChat.UserIdOf(null));
    }

    /// <summary>A scanned or typed code names its item and picks it, without searching the names.</summary>
    [Fact]
    public async Task A_code_picks_its_product_at_onceAsync()
    {
        Product bag = new() { ProductId = "42", Sku = "RE1200", DisplayName = "Sac de moulée 15 kg", IsActive = true };
        FakeLink link = PostScreenTests.Post()
            .Reply<GetItemRequest, Product>(request => request.Sku == "RE1200" ? bag : throw NotFound());

        await using PostScreen screen = await OpenAsync(link);
        ChatProductsFound found = await ChatProductSearch.FindAsync(screen, "  RE1200 ");

        Assert.Same(bag, found.Picked);
        Assert.Equal(0, link.Calls<SearchProductsRequest>());
        GetItemRequest asked = Assert.IsType<GetItemRequest>(Assert.Single(link.Requests, r => r is GetItemRequest));
        Assert.Equal("RE1200", asked.Barcode);
    }

    /// <summary>
    /// Words search the active items without picking any; an unknown code searches them too, and a single item whose
    /// SKU is that code is picked right away.
    /// </summary>
    [Fact]
    public async Task Words_search_the_catalog_and_let_the_employee_chooseAsync()
    {
        Product litter = new() { ProductId = "7", Sku = "LIT-10", DisplayName = "Litière 10 kg", IsActive = true };
        Product toy = new() { ProductId = "8", Sku = "JOU-01", DisplayName = "Jouet souris", IsActive = true };
        FakeLink link = PostScreenTests.Post()
            .Reply<GetItemRequest, Product>(_ => throw NotFound())
            .Reply<SearchProductsRequest, SearchProductsResponse>(request => request.Query switch
            {
                "LIT-10" => new SearchProductsResponse { Items = { litter } },
                _ => new SearchProductsResponse { Items = { litter, toy } },
            });

        await using PostScreen screen = await OpenAsync(link);
        ChatProductsFound words = await ChatProductSearch.FindAsync(screen, "pour chat");
        Assert.Null(words.Picked);
        Assert.Equal(2, words.Found.Count);
        Assert.Equal(0, link.Calls<GetItemRequest>());
        SearchProductsRequest asked = Assert.IsType<SearchProductsRequest>(Assert.Single(link.Requests, r => r is SearchProductsRequest));
        Assert.True(asked.OnlyActive);

        ChatProductsFound code = await ChatProductSearch.FindAsync(screen, "LIT-10");
        Assert.Same(litter, code.Picked);
        Assert.Same(ChatProductsFound.None, await ChatProductSearch.FindAsync(screen, "   "));
    }

    /// <summary>The dialog that attaches a product receives the read as is (RAW mode, no profile): « 3*code » is not parsed.</summary>
    [Fact]
    public async Task The_product_picker_receives_the_raw_readAsync()
    {
        FakeLink link = PostScreenTests.Post();
        link.Live<ScanFeed>(Task.CompletedTask,
            new ScanFeed { State = new ScanInputState { Current = true } },
            new ScanFeed { Raw = new ScanRaw { Code = "3*RE1200", Source = ScanSource.Keyboard } });
        TaskCompletionSource<string> read = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await using PostScreen screen = await OpenAsync(link);
        using (screen.ExpectRaw(item =>
        {
            if (item.Raw is { } raw) read.TrySetResult(raw.Code);
            return Task.CompletedTask;
        }))
        {
            Assert.Equal("3*RE1200", await read.Task.WaitAsync(Patience));
        }

        ScanExpectRequest expected = Assert.IsType<ScanExpectRequest>(Assert.Single(link.Requests, r => r is ScanExpectRequest));
        Assert.Equal(ScanExpectMode.Raw, expected.Mode);
        Assert.False(expected.HasPreset);
    }

    private static RpcException NotFound() => new(new Status(StatusCode.NotFound, "Produit introuvable."));
}
