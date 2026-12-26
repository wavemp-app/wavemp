using AwesomeAssertions;
using WaveMP.Core.StreamingServices.MediaServers;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Tests.Fakes;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.Tests.MediaServers;

/// <summary>
/// Connecting, testing and disconnecting media servers against the fakes of their APIs.
/// </summary>
[TestFixture]
public class MediaServerConnectionServiceTests
{
    private readonly Guid _profile = Guid.NewGuid();
    private MediaServerHarness _harness = null!;

    [SetUp]
    public void SetUp()
    {
        _harness = new MediaServerHarness();
    }

    [TearDown]
    public void TearDown()
    {
        _harness.Dispose();
    }

    private IMediaServerConnectionService Service => _harness.Get<IMediaServerConnectionService>();

    [Test]
    public async Task GetStatesAsync_NothingConnected_NamesEveryKindNotConnected()
    {
        IReadOnlyList<MediaServerConnectionState> states = await Service.GetStatesAsync(_profile);

        states.Select(state => (state.Kind, state.Status, state.OffersRatings, state.OffersPlayCounts))
            .Should().Equal(
                (MediaServerKind.Plex, MediaServerConnectionStatus.NotConnected, true, true),
                (MediaServerKind.Jellyfin, MediaServerConnectionStatus.NotConnected, false, true),
                (MediaServerKind.Emby, MediaServerConnectionStatus.NotConnected, false, true),
                (MediaServerKind.Subsonic, MediaServerConnectionStatus.NotConnected, true, true));
    }

    [TestCase(MediaServerKind.Plex, "Living Room", null)]
    [TestCase(MediaServerKind.Jellyfin, "Home", "Anna")]
    [TestCase(MediaServerKind.Emby, "Home", "Anna")]
    [TestCase(MediaServerKind.Subsonic, "navidrome", "anna")]
    public async Task ConnectAsync_AcceptedLogin_StoresTheConnectionEncrypted(
        MediaServerKind kind,
        string serverName,
        string? accountName)
    {
        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            kind,
            MediaServerHarness.LoginOf(kind));

        result.Status.Should().Be(MediaServerConnectStatus.Connected);
        result.State.Should().BeEquivalentTo(new
        {
            Kind = kind,
            Status = MediaServerConnectionStatus.Connected,
            ServerName = serverName,
            AccountName = accountName,
            ConnectedAt = _harness.Clock.GetUtcNow(),
        });
        StreamingConnection stored = _harness.Connections.Stored.Should().ContainSingle().Subject;
        stored.Service.Should().Be(MediaServerKinds.ServiceOf(kind));
        stored.Status.Should().Be(StreamingConnectionStatus.Active);
        string secret = MediaServerHarness.LoginOf(kind).Secret;
        stored.ProtectedCredential.Should().NotContain(secret);
        stored.ProtectedCredential.Should().NotContain("home");
        (await Service.GetStatesAsync(_profile)).Single(state => state.Kind == kind).Status
            .Should().Be(MediaServerConnectionStatus.Connected);
    }

    [Test]
    public async Task ConnectAsync_Subsonic_StoresATokenWithSaltAndNeverThePassword()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Subsonic);

        MediaServerCredential credential = _harness.Get<IMediaServerCredentialProtector>()
            .Unprotect(_harness.Connections.Stored.Single().ProtectedCredential)!;
        credential.Secret.Should().NotBe(MediaServerHarness.SubsonicPassword);
        credential.Salt.Should().MatchRegex("^[0-9a-f]{16}$");
        credential.Secret.Should().Be(
            Testing.Http.FakeSubsonicServer.TokenOf(MediaServerHarness.SubsonicPassword, credential.Salt!));
        credential.Address.AbsoluteUri.Should().Be(MediaServerHarness.SubsonicUrl);
        _harness.Subsonic.Requests.Should().AllSatisfy(request => request.Should()
            .NotContain("sesame")
            .And.NotContain("p="));
    }

    [Test]
    public async Task ConnectAsync_PlexAddressWithoutScheme_UsesHttp()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);

        MediaServerCredential credential = _harness.Get<IMediaServerCredentialProtector>()
            .Unprotect(_harness.Connections.Stored.Single().ProtectedCredential)!;
        credential.Address.AbsoluteUri.Should().Be(MediaServerHarness.PlexUrl);
        _harness.Web.Requests.Should().AllSatisfy(request =>
            request.Headers["X-Plex-Token"].Should().Be(MediaServerHarness.PlexToken));
    }

    [TestCase(MediaServerKind.Plex)]
    [TestCase(MediaServerKind.Jellyfin)]
    [TestCase(MediaServerKind.Emby)]
    [TestCase(MediaServerKind.Subsonic)]
    public async Task ConnectAsync_WrongSecret_IsRejectedAndStoresNothing(MediaServerKind kind)
    {
        MediaServerLogin login = MediaServerHarness.LoginOf(kind) with { Secret = "wrong" };

        MediaServerConnectResult result = await Service.ConnectAsync(_profile, kind, login);

        result.Status.Should().Be(MediaServerConnectStatus.Rejected);
        _harness.Connections.Stored.Should().BeEmpty();
    }

    [TestCase(MediaServerKind.Jellyfin)]
    [TestCase(MediaServerKind.Emby)]
    public async Task ConnectAsync_UnknownUser_IsUserNotFound(MediaServerKind kind)
    {
        MediaServerLogin login = MediaServerHarness.LoginOf(kind) with { UserName = "Bob" };

        MediaServerConnectResult result = await Service.ConnectAsync(_profile, kind, login);

        result.Status.Should().Be(MediaServerConnectStatus.UserNotFound);
        _harness.Connections.Stored.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_JellyfinKeyOfAUser_FindsTheUserThroughMe()
    {
        _harness.Jellyfin.KeyOfUser = "Anna";

        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            MediaServerKind.Jellyfin,
            MediaServerHarness.LoginOf(MediaServerKind.Jellyfin));

        result.Status.Should().Be(MediaServerConnectStatus.Connected);
        result.State!.AccountName.Should().Be("Anna");
    }

    [Test]
    public async Task ConnectAsync_SubsonicWithoutTokenMethod_IsUnsupported()
    {
        _harness.Subsonic.TokenUnsupported = true;

        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            MediaServerKind.Subsonic,
            MediaServerHarness.LoginOf(MediaServerKind.Subsonic));

        result.Status.Should().Be(MediaServerConnectStatus.Unsupported);
    }

    [Test]
    public async Task ConnectAsync_NoServerAtTheAddress_IsUnavailable()
    {
        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            MediaServerKind.Plex,
            new MediaServerLogin("http://nothing.home:32400", null, "token"));

        result.Status.Should().Be(MediaServerConnectStatus.Unavailable);
    }

    [Test]
    public async Task ConnectAsync_ServerOfAnotherKind_IsUnavailable()
    {
        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            MediaServerKind.Plex,
            new MediaServerLogin(MediaServerHarness.SubsonicUrl, null, "token"));

        result.Status.Should().Be(MediaServerConnectStatus.Unavailable);
    }

    [Test]
    public async Task ConnectAsync_Redirect_IsNotFollowed()
    {
        _harness.Web.On(
            url => url.Host == "redirect.home",
            _ =>
            {
                HttpResponseMessage response = new(System.Net.HttpStatusCode.Found);
                response.Headers.Location = new Uri(MediaServerHarness.PlexUrl);
                return response;
            });

        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            MediaServerKind.Plex,
            new MediaServerLogin("http://redirect.home", null, MediaServerHarness.PlexToken));

        result.Status.Should().Be(MediaServerConnectStatus.Unavailable);
        _harness.Plex.Requests.Should().BeEmpty();
    }

    [TestCase("ftp://server")]
    [TestCase("http://user:secret@server")]
    [TestCase("localhost:32400")]
    [TestCase("http://localhost.:32400")]
    [TestCase("http://127.0.0.1:32400")]
    [TestCase("http://2130706433:32400")]
    [TestCase("http://[::1]:32400")]
    [TestCase("http://[::ffff:127.0.0.1]:32400")]
    [TestCase("http://169.254.169.254")]
    [TestCase("http://0.0.0.0:32400")]
    public async Task ConnectAsync_InvalidAddress_SendsNothing(string address)
    {
        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            MediaServerKind.Plex,
            new MediaServerLogin(address, null, "token"));

        result.Status.Should().Be(MediaServerConnectStatus.InvalidAddress);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_NamesOfTheServerWithControlCharactersAndTooLong_AreCleanedAndShortened()
    {
        _harness.Plex.FriendlyName = "\u001b[31mLiving\u0000 Room\r\n" + new string('x', 300);

        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            MediaServerKind.Plex,
            MediaServerHarness.LoginOf(MediaServerKind.Plex));
        StreamingConnection stored = (await _harness.Connections.FindAsync(_profile, StreamingService.Plex))!;
        MediaServerConnectionState state = (await Service.GetStatesAsync(_profile))[0];

        string expected = ("[31mLiving Room" + new string('x', 300))[..200];
        result.State!.ServerName.Should().Be(expected);
        state.ServerName.Should().Be(expected);
        stored.AccountName.Should().Be(expected);
    }

    [Test]
    public async Task ConnectAsync_NameOfJellyfinWithAControlCharacter_IsCleaned()
    {
        _harness.Jellyfin.ServerName = "Home\u0007";

        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            MediaServerKind.Jellyfin,
            MediaServerHarness.LoginOf(MediaServerKind.Jellyfin));

        result.State!.ServerName.Should().Be("Home");
        result.State.AccountName.Should().Be("Anna");
    }

    [Test]
    public async Task ConnectAsync_KeyWithQuote_IsRejectedWithoutRequest()
    {
        MediaServerConnectResult result = await Service.ConnectAsync(
            _profile,
            MediaServerKind.Jellyfin,
            MediaServerHarness.LoginOf(MediaServerKind.Jellyfin) with { Secret = "abc\", Other=\"x" });

        result.Status.Should().Be(MediaServerConnectStatus.Rejected);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [TestCase(MediaServerKind.Plex)]
    [TestCase(MediaServerKind.Jellyfin)]
    [TestCase(MediaServerKind.Subsonic)]
    public async Task TestAsync_AcceptedConnection_StaysConnected(MediaServerKind kind)
    {
        await _harness.ConnectAsync(_profile, kind);

        StreamingResult<MediaServerConnectionState> result = await Service.TestAsync(_profile, kind);

        result.Value!.Status.Should().Be(MediaServerConnectionStatus.Connected);
    }

    [TestCase(MediaServerKind.Plex)]
    [TestCase(MediaServerKind.Emby)]
    [TestCase(MediaServerKind.Subsonic)]
    public async Task TestAsync_RevokedCredential_BecomesAuthorizationFailedAndAWorkingTestRestoresIt(
        MediaServerKind kind)
    {
        await _harness.ConnectAsync(_profile, kind);
        Action<string> setSecret = kind switch
        {
            MediaServerKind.Plex => value => _harness.Plex.Token = value,
            MediaServerKind.Emby => value => _harness.Emby.ApiKey = value,
            _ => value => _harness.Subsonic.Password = value,
        };
        string original = MediaServerHarness.LoginOf(kind).Secret;
        setSecret("changed");

        StreamingResult<MediaServerConnectionState> failed = await Service.TestAsync(_profile, kind);
        setSecret(original);
        StreamingResult<MediaServerConnectionState> restored = await Service.TestAsync(_profile, kind);

        failed.Value!.Status.Should().Be(MediaServerConnectionStatus.AuthorizationFailed);
        restored.Value!.Status.Should().Be(MediaServerConnectionStatus.Connected);
        _harness.Connections.Stored.Single().Status.Should().Be(StreamingConnectionStatus.Active);
    }

    [Test]
    public async Task TestAsync_AnotherServerAtTheAddress_BecomesAuthorizationFailed()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        _harness.Plex.MachineIdentifier = "another-server";

        StreamingResult<MediaServerConnectionState> result = await Service.TestAsync(
            _profile,
            MediaServerKind.Plex);

        result.Value!.Status.Should().Be(MediaServerConnectionStatus.AuthorizationFailed);
    }

    [Test]
    public async Task TestAsync_RemovedJellyfinUser_BecomesAuthorizationFailed()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Jellyfin);
        _harness.Jellyfin.Users.Clear();

        StreamingResult<MediaServerConnectionState> result = await Service.TestAsync(
            _profile,
            MediaServerKind.Jellyfin);

        result.Value!.Status.Should().Be(MediaServerConnectionStatus.AuthorizationFailed);
    }

    [Test]
    public async Task TestAsync_ServerRenamed_TakesOverTheNewName()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        _harness.Plex.FriendlyName = "Basement";

        StreamingResult<MediaServerConnectionState> result = await Service.TestAsync(
            _profile,
            MediaServerKind.Plex);

        result.Value!.ServerName.Should().Be("Basement");
        (await Service.GetStatesAsync(_profile))[0].ServerName.Should().Be("Basement");
    }

    [Test]
    public async Task TestAsync_ServerDown_IsUnavailableAndKeepsTheConnection()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        _harness.Web.On(url => url.Host == "plex.home", _ => throw new HttpRequestException("Connection refused"));

        StreamingResult<MediaServerConnectionState> result = await Service.TestAsync(
            _profile,
            MediaServerKind.Plex);

        result.Status.Should().Be(StreamingStatus.Unavailable);
        _harness.Connections.Stored.Single().Status.Should().Be(StreamingConnectionStatus.Active);
    }

    [Test]
    public async Task TestAsync_NotConnected_IsNotConnected()
    {
        StreamingResult<MediaServerConnectionState> result = await Service.TestAsync(
            _profile,
            MediaServerKind.Plex);

        result.Status.Should().Be(StreamingStatus.NotConnected);
    }

    [Test]
    public async Task GetStatesAsync_UnreadableCredential_IsAuthorizationFailedWithoutNames()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        StreamingConnection stored = _harness.Connections.Stored.Single();
        await _harness.Connections.SetCredentialAsync(stored.Id, "not-protected");

        MediaServerConnectionState state = (await Service.GetStatesAsync(_profile))[0];

        state.Status.Should().Be(MediaServerConnectionStatus.AuthorizationFailed);
        state.ServerName.Should().BeNull();
    }

    [Test]
    public async Task DisconnectAsync_Connected_DeletesTheStoredCredentials()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Jellyfin);
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);

        bool removed = await Service.DisconnectAsync(_profile, MediaServerKind.Jellyfin);
        bool again = await Service.DisconnectAsync(_profile, MediaServerKind.Jellyfin);

        removed.Should().BeTrue();
        again.Should().BeFalse();
        _harness.Connections.Stored.Select(connection => connection.Service).Should().Equal(StreamingService.Plex);
    }

    [Test]
    public async Task ConnectAsync_Again_ReplacesTheConnectionOfTheKind()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        _harness.Plex.FriendlyName = "Second";

        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);

        _harness.Connections.Stored.Should().ContainSingle();
        (await Service.GetStatesAsync(_profile))[0].ServerName.Should().Be("Second");
    }
}
