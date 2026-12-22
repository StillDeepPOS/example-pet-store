using Grpc.Core;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Plugins.Pets.Contracts;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Extensions the pet store requires, read through the contract over a simulated link (<see cref="RequiredExtensions"/>): the
/// post's first, then the server's species only when it answers; nothing is decided on screen.
/// </summary>
public sealed class RequiredExtensionsTests
{
    private static HostLocalSettings Loaded(params string[] codes)
    {
        HostLocalSettings local = new();
        local.Extensions.AddRange(codes.Select(code => new HostLoadedExtension { Code = code }));
        return local;
    }

    private static PostScreenTests.FakeLink Post(HostLocalSettings local, HostLinkState link, int species)
        => PostScreenTests.Post()
            .Reply<HostGetLocalSettingsRequest, HostLocalSettings>(_ => local)
            .Reply<GetSyncStatusRequest, SyncStatus>(_ => new SyncStatus { Link = link })
            .Reply<ListDocumentsRequest, ListDocumentsResponse>(_ =>
            {
                ListDocumentsResponse response = new();
                response.Documents.AddRange(Enumerable.Range(0, species).Select(i => new Document { DocumentId = $"019a0000-0000-7000-8000-00000000000{i}" }));
                return response;
            });

    [Fact]
    public void The_codes_are_those_of_the_extensions()
    {
        Assert.Equal(PetsExtension.Code, RequiredExtensions.Pets);
        Assert.Equal(PetsExtension.Species, RequiredExtensions.Species);
    }

    [Fact]
    public void The_post_says_first_what_it_lacks()
    {
        Assert.Equal(MissingExtension.CashRounding, RequiredExtensions.OnPost(Loaded()));
        Assert.Equal(MissingExtension.CashRounding, RequiredExtensions.OnPost(Loaded("pets")));
        Assert.Equal(MissingExtension.PetsOnPost, RequiredExtensions.OnPost(Loaded("cash_rounding")));
        Assert.Equal(MissingExtension.None, RequiredExtensions.OnPost(Loaded("cash_rounding", "pets")));
        // Sign is no longer required: the adoption contract prints simulated on screen, like the receipt.
        Assert.Equal(MissingExtension.None, RequiredExtensions.OnPost(Loaded("cash_rounding", "pets", "signature")));
    }

    [Fact]
    public async Task A_joined_server_without_species_lacks_the_petsAsync()
    {
        PostScreenTests.FakeLink link = Post(Loaded("cash_rounding", "pets", "signature"), HostLinkState.Online, species: 0);
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        Assert.Equal(MissingExtension.PetsOnServer, await RequiredExtensions.CheckAsync(screen));
        ListDocumentsRequest asked = Assert.Single(link.Requests.OfType<ListDocumentsRequest>());
        Assert.Equal(PetsExtension.Species, asked.TypeCode);
    }

    [Fact]
    public async Task A_joined_server_with_species_lacks_nothingAsync()
    {
        await using PostScreen screen = await PostScreen.OpenAsync(Post(Loaded("cash_rounding", "pets", "signature"), HostLinkState.Slow, species: 1),
            new PostScreenOptions { PostLabel = "Caisse boutique" });

        Assert.Equal(MissingExtension.None, await RequiredExtensions.CheckAsync(screen));
    }

    /// <summary>Server unreachable: only the post is checked, the server will be read when it comes back.</summary>
    [Fact]
    public async Task An_offline_post_checks_only_itselfAsync()
    {
        PostScreenTests.FakeLink link = Post(Loaded("cash_rounding", "pets", "signature"), HostLinkState.Offline, species: 0);
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        Assert.Equal(MissingExtension.None, await RequiredExtensions.CheckAsync(screen));
        Assert.Equal(0, link.Calls<ListDocumentsRequest>());

        PostScreenTests.FakeLink bare = Post(Loaded("cash_rounding", "signature"), HostLinkState.Online, species: 1);
        await using PostScreen lacking = await PostScreen.OpenAsync(bare, new PostScreenOptions { PostLabel = "Caisse boutique" });
        Assert.Equal(MissingExtension.PetsOnPost, await RequiredExtensions.CheckAsync(lacking));
        Assert.Equal(0, bare.Calls<ListDocumentsRequest>());
    }

    /// <summary>
    /// New post, server unreachable: the extensions that come from the server are not there yet, the refusal names the server
    /// and not an extension to install.
    /// </summary>
    [Fact]
    public async Task An_offline_post_without_its_extensions_never_received_themAsync()
    {
        PostScreenTests.FakeLink link = Post(Loaded(), HostLinkState.Offline, species: 0);
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        Assert.Equal(MissingExtension.NotReceived, await RequiredExtensions.CheckAsync(screen));
        Assert.Equal(0, link.Calls<ListDocumentsRequest>());
    }

    /// <summary>
    /// Link back announced: the server is checked even if the link state read by the screen has not followed; the post's
    /// extensions are read again on each check.
    /// </summary>
    [Fact]
    public async Task A_server_said_joined_is_checked_even_before_the_link_is_rereadAsync()
    {
        PostScreenTests.FakeLink link = Post(Loaded("cash_rounding", "pets", "signature"), HostLinkState.Offline, species: 0);
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        Assert.Equal(MissingExtension.PetsOnServer, await RequiredExtensions.CheckAsync(screen, serverJoined: true));
        Assert.Equal(1, link.Calls<ListDocumentsRequest>());
        Assert.Equal(2, link.Calls<HostGetLocalSettingsRequest>());
    }

    /// <summary>Post settings unreadable: nothing is refused for not reading them, the host shows the refusal and opens the post.</summary>
    [Fact]
    public async Task Unread_local_settings_never_pass_for_a_missing_extensionAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<GetSyncStatusRequest, SyncStatus>(_ => new SyncStatus { Link = HostLinkState.Online });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        await Assert.ThrowsAsync<RpcException>(() => RequiredExtensions.CheckAsync(screen));
        Assert.Equal(0, link.Calls<ListDocumentsRequest>());
    }

    /// <summary>A refused species read comes back as is: the host shows it and opens the post.</summary>
    [Fact]
    public async Task A_refused_species_read_is_left_to_the_hostAsync()
    {
        PostScreenTests.FakeLink link = PostScreenTests.Post()
            .Reply<HostGetLocalSettingsRequest, HostLocalSettings>(_ => Loaded("cash_rounding", "pets", "signature"))
            .Reply<GetSyncStatusRequest, SyncStatus>(_ => new SyncStatus { Link = HostLinkState.Online });
        await using PostScreen screen = await PostScreen.OpenAsync(link, new PostScreenOptions { PostLabel = "Caisse boutique" });

        await Assert.ThrowsAsync<RpcException>(() => RequiredExtensions.CheckAsync(screen));
    }

    [Theory]
    [InlineData(ChatRegisterLinkState.Online, true)]
    [InlineData(ChatRegisterLinkState.Uncertain, true)]
    [InlineData(ChatRegisterLinkState.Slow, true)]
    [InlineData(ChatRegisterLinkState.Offline, false)]
    [InlineData(ChatRegisterLinkState.ServerDatabaseDown, false)]
    [InlineData(ChatRegisterLinkState.Unspecified, false)]
    public void The_link_says_when_the_server_joins(ChatRegisterLinkState state, bool joined)
        => Assert.Equal(joined, RequiredExtensions.Joined(new RegisterLinkChangedEvent { State = state }));

    /// <summary>The refusal's title names the missing extension, like the text: before, it always said « Extension Animaux absente ».</summary>
    [Theory]
    [InlineData(MissingExtension.CashRounding, "Extension Arrondi du comptant absente", "Cash rounding extension missing")]
    [InlineData(MissingExtension.PetsOnPost, "Extension Animaux absente", "Pets extension missing")]
    [InlineData(MissingExtension.PetsOnServer, "Extension Animaux absente", "Pets extension missing")]
    [InlineData(MissingExtension.NotReceived, "Serveur injoignable", "Server unreachable")]
    public void The_refusal_title_names_the_missing_extension(MissingExtension missing, string french, string english)
        => Assert.Equal((french, english), RequiredExtensions.Title(missing));

}