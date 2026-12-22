using System.Collections.Concurrent;
using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Client;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Opening the screen on the contract (<see cref="PostScreen"/>, over <see cref="ContractScreen"/>), over a simulated link:
/// language of refusal texts and labels, the post's time zone, the store's name, followed session and shift on every call,
/// link, startup and clock of the post, expected badges, activity, events and re-read after a disconnect. No engine
/// runs: the link returns what the contract promises.
/// </summary>
public sealed class PostScreenTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-CA");
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-CA");
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>2026-11-13 23:00 UTC = 18:00 in Toronto (Eastern Standard Time).</summary>
    private static readonly Timestamp Evening = Timestamp.FromDateTime(new DateTime(2026, 11, 13, 23, 0, 0, DateTimeKind.Utc));

    private const string FirstShift = "019a0000-0000-7000-8000-0000000f0001";
    private const string SecondShift = "019a0000-0000-7000-8000-0000000f0002";

    internal static FakeLink Post(string companyName = "Animalerie du Lac")
        => new FakeLink()
            .Reply<HostListRefusalTextsRequest, HostListRefusalTextsResponse>(request => new HostListRefusalTextsResponse
            {
                Locale = request.Locale,
                Version = "1",
                Texts =
                {
                    new HostRefusalText { Code = "shift_closed", Message = request.Locale == "en-CA" ? "This shift is closed." : "Ce quart est fermé." },
                    new HostRefusalText { Code = "scan_not_sealed", Message = request.Locale == "en-CA" ? "Unsealed badge." : "Badge non scellé." },
                    new HostRefusalText { Code = "quantity_invalid", Message = request.Locale == "en-CA" ? "The quantity must be positive." : "La quantité doit être positive." },
                    new HostRefusalText
                    {
                        Code = "scan_expect_closed",
                        Message = request.Locale == "en-CA" ? "Read ignored: the screen that expected it closed. Scan again." : "Lecture ignorée : l'écran qui l'attendait est fermé. Relisez.",
                    },
                },
            })
            .Reply<SessionClockRequest, SessionClock>(_ => new SessionClock { ZonesKnown = true, ServerZone = "America/Toronto", PostZone = "America/Toronto" })
            // Eastern standard time all year: enough for a November evening.
            .Reply<SessionZoneRulesRequest, SessionZoneRulesResponse>(_ => new SessionZoneRulesResponse
            {
                Rules = { new SessionZoneRules { Zone = "America/Toronto", FirstUtcOffsetSeconds = -5 * 3600 } },
            })
            .Reply<GetPostConfigRequest, PostConfig>(_ => new PostConfig { Store = new StoreInfo { CompanyName = companyName } });

    [Fact]
    public async Task The_screen_opens_in_its_language_at_the_time_of_the_postAsync()
    {
        FakeLink link = Post();
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions
        {
            PostLabel = "Caisse boutique",
            Culture = English,
            DisplayLocale = "en-CA",
        });

        Assert.Equal("en-CA", screen.Refusals.Locale);
        Assert.Equal("This shift is closed.", screen.Explain(Refused("shift_closed")));
        Assert.Equal(PostScreen.UnknownStoreName, screen.StoreName);
        Assert.Equal("Caisse boutique", screen.PostLabel);
        Assert.Equal("Animalerie du Lac", await screen.RefreshStoreNameAsync());
        Assert.Equal("Animalerie du Lac", screen.StoreName);
        Assert.Equal(new DateTime(2026, 11, 13, 18, 0, 0).ToString("MMM d, yyyy HH:mm", English), screen.Format.DateTimeLabel(Evening));
        Assert.All(link.Headers, headers => Assert.Equal("en-CA", headers.GetValue(IntelligenceClient.DisplayLocaleHeader)));
    }

    [Fact]
    public async Task A_french_screen_writes_the_day_firstAsync()
    {
        await using PostScreen screen = await PostScreen.OpenAsync(Post(), new PostScreenOptions { PostLabel = "Caisse boutique", Culture = French });

        Assert.Equal(new DateTime(2026, 11, 13, 18, 0, 0).ToString("d MMM yyyy HH:mm", French), screen.Format.DateTimeLabel(Evening));
        Assert.Equal("-", screen.Format.DateTimeLabel(null));
        Assert.Equal("18:00", screen.Format.TimeLabel(Evening));
        Assert.Equal("Ce quart est fermé.", screen.Explain(Refused("shift_closed")));
    }

    /// <summary>A code the table does not know keeps the call's text; the screen decides on the code, never on that text.</summary>
    [Fact]
    public async Task An_unknown_code_keeps_the_text_of_the_callAsync()
    {
        await using PostScreen screen = await PostScreen.OpenAsync(Post(), new PostScreenOptions { PostLabel = "Caisse boutique" });

        Assert.Equal("Texte de l'appel.", screen.Explain(Refused("code_inconnu")));
    }

    /// <summary>A company without a name takes the post's label; a post that reads nothing keeps the defaults.</summary>
    [Fact]
    public async Task The_store_name_falls_back_like_the_registerAsync()
    {
        await using PostScreen unnamed = await PostScreen.OpenAsync(Post(companyName: string.Empty), new PostScreenOptions { PostLabel = "Caisse boutique" });
        Assert.Equal("Caisse boutique", await unnamed.RefreshStoreNameAsync());

        await using PostScreen unreached = await PostScreen.OpenAsync(new FakeLink(), new PostScreenOptions { PostLabel = "Caisse boutique" });
        Assert.Equal(PostScreen.UnknownStoreName, unreached.StoreName);
        Assert.Equal(string.Empty, unreached.Refusals.Locale);
        Assert.False(SessionRights.SignedIn(unreached.State));
        Assert.False(unreached.ServerConnected);
        Assert.Equal(string.Empty, unreached.Clock.Warning);
        Assert.False(unreached.Local.DemoMode);
        await Assert.ThrowsAsync<RpcException>(() => unreached.RefreshStoreNameAsync());
    }

    /// <summary>The stream delivers each event to the subscribed screens; reconnected after a drop, it makes them read their state again.</summary>
    [Fact]
    public async Task Events_reach_the_listeners_and_a_reconnection_asks_for_a_rereadAsync()
    {
        FakeLink link = Post();
        link.Events.Add([new Event { EventId = "e1", PostId = "3", Notice = new NoticeEvent { Message = "Bonjour." } }]);
        TaskCompletionSource<Event> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource reread = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });
        using IDisposable listening = screen.Events.Listen(e =>
        {
            received.TrySetResult(e);
            return Task.CompletedTask;
        }, Event.PayloadOneofCase.Notice);
        using IDisposable rereading = screen.Events.OnResumed(() =>
        {
            reread.TrySetResult();
            return Task.CompletedTask;
        });
        link.Open.TrySetResult();

        Assert.Equal("e1", (await received.Task.WaitAsync(Patience)).EventId);
        await reread.Task.WaitAsync(Patience);
    }

    /// <summary>
    /// The session read at opening holds until the first followed state; then the highest revision wins, its permissions
    /// as well as its shift, which goes on every call (<c>x-shift-id</c>).
    /// </summary>
    [Fact]
    public async Task The_session_is_followed_and_its_shift_goes_on_each_callAsync()
    {
        FakeLink link = Post()
            .Reply<SessionGetRequest, SessionState>(_ => Signed(1, FirstShift, "shift.close"));
        TaskCompletionSource follow = new(TaskCreationOptions.RunContinuationsAsynchronously);
        link.Live<SessionState>(follow.Task, Signed(2, SecondShift, "shift.close", "shift.force_close"));

        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });
        Assert.Equal(FirstShift, screen.State.Shift.ShiftId);
        Assert.True(screen.Can("shift.close"));
        Assert.False(screen.Can("shift.force_close"));

        follow.TrySetResult();
        await Eventually(() => screen.State.Revision == 2 && screen.Client.ShiftId == SecondShift);
        Assert.Equal(SecondShift, screen.State.Shift.ShiftId);
        Assert.True(screen.Can("shift.force_close"));
        await screen.RefreshStoreNameAsync();
        Assert.Equal(SecondShift, link.Headers[^1].GetValue(IntelligenceClient.ShiftIdHeader));
    }

    /// <summary>The post's link, startup and clock read at opening, read again when the post announces a change.</summary>
    [Fact]
    public async Task The_link_startup_and_clock_follow_the_registerAsync()
    {
        bool back = false;
        FakeLink link = Post()
            .Reply<GetSyncStatusRequest, SyncStatus>(_ => Volatile.Read(ref back)
                ? new SyncStatus { Link = HostLinkState.Online, Startup = new HostStartup { State = HostStartupState.Done } }
                : new SyncStatus
                {
                    Link = HostLinkState.Offline,
                    Startup = new HostStartup { State = HostStartupState.DamagedNeedsServer, NeedsServer = true, ProblemMessage = "Base locale endommagée." },
                })
            .Reply<SessionClockRequest, SessionClock>(_ => new SessionClock
            {
                ZonesKnown = true,
                ServerZone = "America/Toronto",
                Warning = Volatile.Read(ref back) ? string.Empty : "Horloge en avance de 4 min.",
            });
        link.Events.Add([
            new Event { EventId = "l1", RegisterLinkChanged = new RegisterLinkChangedEvent { State = ChatRegisterLinkState.Online } },
            new Event { EventId = "c1", RegisterClockChanged = new RegisterClockChangedEvent() },
        ]);

        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });
        Assert.False(screen.ServerConnected);
        Assert.True(screen.Sync.Startup.NeedsServer);
        Assert.Equal("Base locale endommagée.", screen.Sync.Startup.ProblemMessage);
        Assert.Equal("Horloge en avance de 4 min.", screen.Clock.Warning);

        TaskCompletionSource clock = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable listening = screen.Events.Listen(_ =>
        {
            clock.TrySetResult();
            return Task.CompletedTask;
        }, Event.PayloadOneofCase.RegisterClockChanged);
        Volatile.Write(ref back, true);
        link.Open.TrySetResult();

        await clock.Task.WaitAsync(Patience);
        Assert.True(screen.ServerConnected);
        Assert.False(screen.Sync.Startup.NeedsServer);
        Assert.Equal(string.Empty, screen.Clock.Warning);
    }

    /// <summary>
    /// An expected badge (SHIFT profile) reaches the screen with its whole code; a refused read and an unknown badge arrive
    /// through the same stream, with the post's text as is. A <c>scan_*</c> notice of the post is no longer listened to: it goes to the other
    /// screens, never twice to this one.
    /// </summary>
    [Fact]
    public async Task A_badge_reaches_the_screen_while_it_is_expectedAsync()
    {
        FakeLink link = Post();
        link.Live<ScanFeed>(Task.CompletedTask,
            new ScanFeed { State = new ScanInputState { Current = true } },
            new ScanFeed { Read = new ScanResult { Code = "E0042 WX:abc", Found = true, Employee = new ScanEmployee { Sealed = true, User = new UserSummary { Login = "marie" } } } },
            new ScanFeed { Refused = new ScanRefused { ScanId = "s1", RefusalCode = "scan_not_sealed", Message = "Unsealed badge, from the post." } },
            new ScanFeed { Refused = new ScanRefused { ScanId = "s2", RefusalCode = "scan_not_sealed" } },
            new ScanFeed { Read = new ScanResult { Code = "E0099 WX:def", Found = false, Message = "Badge unknown on this register." } });
        link.Events.Add([new Event { EventId = "n1", Notice = new NoticeEvent { Code = "scan_not_sealed", Message = "Texte du poste." } }]);
        link.Open.TrySetResult();
        TaskCompletionSource<ScanResult> read = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<string> refused = new();

        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique", Culture = English, DisplayLocale = "en-CA" });
        using (screen.ExpectBadges(badge =>
        {
            read.TrySetResult(badge);
            return Task.CompletedTask;
        }, text =>
        {
            refused.Enqueue(text);
            return Task.CompletedTask;
        }))
        {
            Assert.Equal("E0042 WX:abc", (await read.Task.WaitAsync(Patience)).Code);
            await Eventually(() => refused.Count == 3);
            await Task.Delay(100);
        }

        Assert.Equal(["Unsealed badge, from the post.", "Unsealed badge.", "Badge unknown on this register."], refused.ToArray());
        ScanExpectRequest expected = Assert.IsType<ScanExpectRequest>(Assert.Single(link.Requests, r => r is ScanExpectRequest));
        Assert.Equal(ScanProfilePreset.Shift, expected.Preset);
    }

    /// <summary>
    /// A <c>0*</c> quantity typed before the badge (<c>quantity_invalid</c>) and an unsealed badge of an
    /// employee signed in without a shift (the read takes the shift of the post's session) reach the sign-in or
    /// opening screen through the same refused stream, with the post's text, otherwise the code's; none opens a session. A read
    /// sent to a screen already closed (<c>scan_expect_closed</c>) is decided on its code and told with the post's text.
    /// </summary>
    [Fact]
    public async Task A_refused_quantity_or_an_unsealed_badge_without_a_shift_reaches_the_badge_screenAsync()
    {
        FakeLink link = Post();
        link.Live<ScanFeed>(Task.CompletedTask,
            new ScanFeed { State = new ScanInputState { Current = true } },
            new ScanFeed { Refused = new ScanRefused { ScanId = "q1", RefusalCode = "quantity_invalid", Message = "Quantity must be at least 1, from the post.", Source = ScanSource.Keyboard } },
            new ScanFeed { Refused = new ScanRefused { ScanId = "q2", RefusalCode = "quantity_invalid", Source = ScanSource.Keyboard } },
            new ScanFeed { Refused = new ScanRefused { ScanId = "b1", RefusalCode = "scan_not_sealed", Message = "Only a sealed badge reads without a shift." } },
            new ScanFeed { Read = new ScanResult { Code = "E0042 WX:abc", Found = true, Employee = new ScanEmployee { Sealed = true, User = new UserSummary { Login = "marie" } } } });
        link.Open.TrySetResult();
        TaskCompletionSource<ScanResult> read = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ConcurrentQueue<string> refused = new();

        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique", Culture = English, DisplayLocale = "en-CA" });
        using (screen.ExpectBadges(badge =>
        {
            read.TrySetResult(badge);
            return Task.CompletedTask;
        }, text =>
        {
            refused.Enqueue(text);
            return Task.CompletedTask;
        }))
        {
            Assert.Equal("E0042 WX:abc", (await read.Task.WaitAsync(Patience)).Code);
            await Eventually(() => refused.Count == 3);
        }

        Assert.Equal(["Quantity must be at least 1, from the post.", "The quantity must be positive.", "Only a sealed badge reads without a shift."], refused.ToArray());
        RpcException closed = Refused("scan_expect_closed");
        Assert.Equal("scan_expect_closed", Refusal.Of(closed).Code);
        Assert.Equal("Read ignored: the screen that expected it closed. Scan again.", screen.Explain(closed));
    }

    /// <summary>The employee's activity goes to the post at most once every 5 seconds: one call, not a burst.</summary>
    [Fact]
    public async Task Activity_is_reported_at_most_every_five_secondsAsync()
    {
        FakeLink link = Post().Reply<SessionActivityRequest, SessionActivityResponse>(_ => new SessionActivityResponse());
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        screen.NoteActivity();
        screen.NoteActivity();
        screen.NoteActivity();

        await Eventually(() => link.Calls<SessionActivityRequest>() == 1);
        await Task.Delay(100);
        Assert.Equal(1, link.Calls<SessionActivityRequest>());
    }

    private static SessionState Signed(long revision, string shiftId, params string[] permissions)
        => new()
        {
            Revision = revision,
            User = new UserSummary { UserId = "12", Login = "marie", DisplayName = "Marie" },
            Permissions = { permissions },
            Shift = new Shift { ShiftId = shiftId, Status = ShiftStatus.Open },
        };

    internal static async Task Eventually(Func<bool> condition)
    {
        DateTime until = DateTime.UtcNow + Patience;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < until, "Condition jamais atteinte.");
            await Task.Delay(20);
        }
    }

    internal static RpcException Refused(string code)
        => new(new Status(StatusCode.FailedPrecondition, "Texte de l'appel."), new Metadata { { Refusal.FailureCodeTrailer, code } });

    /// <summary>
    /// Simulated link: one reply per request and reply type (<c>PreviewRefund</c> and <c>RefundTransaction</c> take the
    /// same request), otherwise <c>UNIMPLEMENTED</c>. The event stream returns one list per
    /// subscription (then drops), and waits forever after that (live link); a live stream (<see cref="Live{T}"/>) returns its
    /// list then waits; any other stream waits. Keeps the headers and requests of each call.
    /// </summary>
    internal sealed class FakeLink : CallInvoker
    {
        private readonly Dictionary<(System.Type Request, System.Type Response), Func<object, object>> _replies = [];
        private readonly Dictionary<System.Type, (Task Gate, object[] Items)> _live = [];
        private readonly Dictionary<System.Type, object[]> _finite = [];
        private readonly Dictionary<System.Type, (Task Gate, object Item)[]> _stepped = [];
        private readonly ConcurrentDictionary<System.Type, int> _calls = new();
        private readonly Lock _gate = new();
        private readonly List<Metadata> _headers = [];
        private readonly List<object> _requests = [];
        private int _subscriptions;

        /// <summary>Events returned on each subscription, in order; past that, an empty stream that waits.</summary>
        public List<IReadOnlyList<Event>> Events { get; } = [];

        /// <summary>The first event waits until the screen has subscribed.</summary>
        public TaskCompletionSource Open { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<Metadata> Headers
        {
            get
            {
                lock (_gate)
                {
                    return [.. _headers];
                }
            }
        }

        public IReadOnlyList<object> Requests
        {
            get
            {
                lock (_gate)
                {
                    return [.. _requests];
                }
            }
        }

        public int Calls<TRequest>() => _calls.GetValueOrDefault(typeof(TRequest));

        public FakeLink Reply<TRequest, TResponse>(Func<TRequest, TResponse> reply)
            where TRequest : class
            where TResponse : class
        {
            _replies[(typeof(TRequest), typeof(TResponse))] = request => reply((TRequest)request);
            return this;
        }

        /// <summary>Each call of the <typeparamref name="T"/> stream returns <paramref name="items"/> once <paramref name="gate"/> is passed, then waits.</summary>
        public void Live<T>(Task gate, params T[] items)
            where T : class
            => _live[typeof(T)] = (gate, [.. items]);

        /// <summary>Each call of the <typeparamref name="T"/> stream returns each item once its own gate is passed, then waits.</summary>
        public void Stepped<T>(params (Task Gate, T Item)[] steps)
            where T : class
            => _stepped[typeof(T)] = [.. steps.Select(step => (step.Gate, (object)step.Item))];

        /// <summary>Each call of the <typeparamref name="T"/> stream returns <paramref name="items"/>, then ends (content read to the end).</summary>
        public FakeLink Finite<T>(params T[] items)
            where T : class
        {
            _finite[typeof(T)] = [.. items];
            return this;
        }

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
            => throw new NotSupportedException();

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
        {
            Keep(options, request);
            Task<TResponse> answer = _replies.TryGetValue((typeof(TRequest), typeof(TResponse)), out Func<object, object>? reply)
                ? Task.FromResult((TResponse)reply(request))
                : Task.FromException<TResponse>(new RpcException(new Status(StatusCode.Unimplemented, "Non servi.")));
            return new AsyncUnaryCall<TResponse>(answer, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });
        }

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
        {
            Keep(options, request);
            Stream<TResponse> stream;
            if (typeof(TResponse) == typeof(Event))
            {
                int index = Interlocked.Increment(ref _subscriptions) - 1;
                IReadOnlyList<TResponse> items = index < Events.Count ? [.. Events[index].Cast<TResponse>()] : [];
                stream = new Stream<TResponse>(items, waitAtEnd: index >= Events.Count, Open.Task);
            }
            else if (_stepped.TryGetValue(typeof(TResponse), out (Task Gate, object Item)[]? steps))
            {
                stream = new Stream<TResponse>([.. steps.Select(step => (TResponse)step.Item)], waitAtEnd: true, Task.CompletedTask, [.. steps.Select(step => step.Gate)]);
            }
            else if (_live.TryGetValue(typeof(TResponse), out (Task Gate, object[] Items) live))
            {
                stream = new Stream<TResponse>([.. live.Items.Cast<TResponse>()], waitAtEnd: true, live.Gate);
            }
            else if (_finite.TryGetValue(typeof(TResponse), out object[]? finite))
            {
                stream = new Stream<TResponse>([.. finite.Cast<TResponse>()], waitAtEnd: false, Task.CompletedTask);
            }
            else
            {
                stream = new Stream<TResponse>([], waitAtEnd: true, Task.CompletedTask);
            }
            return new AsyncServerStreamingCall<TResponse>(stream, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });
        }

        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options)
            => throw new NotSupportedException();

        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options)
            => throw new NotSupportedException();

        private void Keep(CallOptions options, object request)
        {
            _calls.AddOrUpdate(request.GetType(), 1, (_, count) => count + 1);
            lock (_gate)
            {
                _headers.Add(options.Headers ?? []);
                _requests.Add(request);
            }
        }
    }

    /// <summary>
    /// Stream of a list returned as soon as <paramref name="open"/> completes (or each item at its gate, <paramref name="gates"/>);
    /// then it ends (drop) or waits for cancellation (live link).
    /// </summary>
    private sealed class Stream<T>(IReadOnlyList<T> items, bool waitAtEnd, Task open, IReadOnlyList<Task>? gates = null) : IAsyncStreamReader<T>
    {
        private int _next = -1;

        public T Current => items[_next];

        public async Task<bool> MoveNext(CancellationToken cancellationToken)
        {
            if (_next + 1 < items.Count)
            {
                await (gates?[_next + 1] ?? open).WaitAsync(cancellationToken);
                _next++;
                return true;
            }
            if (waitAtEnd)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            return false;
        }
    }
}
