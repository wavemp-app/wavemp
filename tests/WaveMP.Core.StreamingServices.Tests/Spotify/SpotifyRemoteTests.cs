using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.Spotify.Models;
using WaveMP.Core.StreamingServices.Tests.Fakes;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.Tests.Spotify;

[TestFixture]
public class SpotifyRemoteTests
{
    private const string Player = """
        {
          "is_playing": true,
          "progress_ms": 61000,
          "context": {"uri": "spotify:playlist:list1"},
          "device": {"id": "dev1", "name": "Kitchen", "type": "Speaker", "is_active": true,
            "volume_percent": 140, "supports_volume": true},
          "item": {"id": "t1", "uri": "spotify:track:t1", "name": "Song", "duration_ms": 180000,
            "artists": [{"name": "K.Flay"}, {"name": "Guest"}],
            "album": {"name": "Solutions", "images": [
              {"url": "https://i.scdn.co/large", "width": 640},
              {"url": "https://i.scdn.co/small", "width": 64},
              {"url": "https://i.scdn.co/medium", "width": 300}]},
            "external_urls": {"spotify": "https://open.spotify.com/track/t1"}}
        }
        """;

    private readonly Guid _profile = Guid.NewGuid();
    private StreamingHarness _harness = null!;

    [SetUp]
    public async Task SetUp()
    {
        _harness = new StreamingHarness();
        _harness.SetApp(_profile);
        await _harness.ConnectAsync(_profile);
    }

    [TearDown]
    public void TearDown()
    {
        _harness.Dispose();
    }

    [Test]
    public async Task GetPlayerAsync_Playing_ReadsSongDeviceAndPosition()
    {
        _harness.IssueTokens();
        _harness.OnApi("me/player", Player);

        StreamingResult<SpotifyPlayer> result = await Remote().GetPlayerAsync(_profile);

        SpotifyPlayer player = result.Value!;
        player.IsActive.Should().BeTrue();
        player.IsPlaying.Should().BeTrue();
        player.Progress.Should().Be(TimeSpan.FromSeconds(61));
        player.ContextUri.Should().Be("spotify:playlist:list1");
        player.Device!.VolumePercent.Should().Be(100);
        player.Track!.Artists.Should().Equal("K.Flay", "Guest");
        player.Track.Image.Should().Be(new SpotifyImage("https://i.scdn.co/large", "https://i.scdn.co/medium"));
        _harness.ApiCalls.Single().PathAndQuery.Should().Be("/v1/me/player?additional_types=track,episode");
    }

    [Test]
    public async Task GetPlayerAsync_NoDevice_IsInactive()
    {
        _harness.IssueTokens();
        _harness.OnApi("me/player", _ => new HttpResponseMessage(HttpStatusCode.NoContent));

        StreamingResult<SpotifyPlayer> result = await Remote().GetPlayerAsync(_profile);

        result.Value.Should().Be(SpotifyPlayer.Inactive);
    }

    [Test]
    public async Task Requests_TokenStillValid_AreSentWithTheKeptToken()
    {
        _harness.IssueTokens();
        _harness.OnApi("me/player/devices", """{"devices": []}""");

        await Remote().GetDevicesAsync(_profile);
        _harness.Clock.Advance(TimeSpan.FromMinutes(50));
        await Remote().GetDevicesAsync(_profile);
        _harness.Clock.Advance(TimeSpan.FromMinutes(9.5));
        await Remote().GetDevicesAsync(_profile);

        _harness.TokenForms.Should().HaveCount(2);
        _harness.TokenForms[0].Should().Contain("grant_type=refresh_token").And.Contain("refresh_token=stored-refresh");
        _harness.Web.Requests.Where(request => request.Url.Host == "api.spotify.com")
            .Select(request => request.Headers["Authorization"])
            .Should().Equal("Bearer access-1", "Bearer access-1", "Bearer access-2");
    }

    [Test]
    public async Task Requests_SpotifyIssuesANewRefreshToken_StoresItEncrypted()
    {
        _harness.IssueTokens(rotate: true);
        _harness.OnApi("me/player/devices", """{"devices": []}""");

        await Remote().GetDevicesAsync(_profile);

        StreamingConnection stored = _harness.Connections.Stored.Single();
        _harness.Get<ISpotifyCredentialProtector>().Unprotect(stored.ProtectedCredential)!.RefreshToken
            .Should().Be("refresh-1");
        stored.ProtectedCredential.Should().NotContain("refresh-1");
    }

    [Test]
    public async Task Requests_TokenRefusedOnce_AreSentAgainWithAFreshToken()
    {
        _harness.IssueTokens();
        int calls = 0;
        _harness.OnApi(
            "me/player/devices",
            _ => ++calls == 1
                ? StreamingHarness.Json("{}", HttpStatusCode.Unauthorized)
                : StreamingHarness.Json("""{"devices": [{"id": "d", "name": "Phone", "type": "Smartphone"}]}"""));

        StreamingResult<IReadOnlyList<SpotifyDevice>> result = await Remote().GetDevicesAsync(_profile);

        result.Value!.Should().ContainSingle().Which.Name.Should().Be("Phone");
        _harness.TokenForms.Should().HaveCount(2);
        _harness.Connections.Stored.Single().Status.Should().Be(StreamingConnectionStatus.Active);
    }

    [Test]
    public async Task Requests_FreshTokenRefusedAsWell_MarkTheConnectionAsFailed()
    {
        _harness.IssueTokens();
        _harness.OnApi("me/player/devices", "{}", HttpStatusCode.Unauthorized);

        StreamingResult<IReadOnlyList<SpotifyDevice>> result = await Remote().GetDevicesAsync(_profile);

        result.Status.Should().Be(StreamingStatus.AuthorizationFailed);
        _harness.Connections.Stored.Single().Status.Should().Be(StreamingConnectionStatus.AuthorizationFailed);
        (await Remote().GetDevicesAsync(_profile)).Status.Should().Be(StreamingStatus.AuthorizationFailed);
        _harness.TokenForms.Should().HaveCount(2);
    }

    [Test]
    public async Task Requests_AppChanged_AreAuthorizationFailedWithoutSendingTheOldToken()
    {
        _harness.SetApp(_profile, "newApp");
        _harness.IssueTokens();

        StreamingResult<SpotifyPlayer> result = await Remote().GetPlayerAsync(_profile);

        result.Status.Should().Be(StreamingStatus.AuthorizationFailed);
        _harness.Web.Requests.Should().BeEmpty();
        _harness.Connections.Stored.Single().Status.Should().Be(StreamingConnectionStatus.AuthorizationFailed);
    }

    [Test]
    public async Task Requests_NotConnectedOrNotConfigured_AskSpotifyNothing()
    {
        var other = Guid.NewGuid();

        (await Remote().GetPlayerAsync(other)).Status.Should().Be(StreamingStatus.NotConfigured);
        _harness.SetApp(other);
        (await Remote().GetPlayerAsync(other)).Status.Should().Be(StreamingStatus.NotConnected);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [TestCase(HttpStatusCode.Forbidden, """{"error": {"status": 403, "reason": "PREMIUM_REQUIRED"}}""",
        StreamingStatus.PremiumRequired)]
    [TestCase(HttpStatusCode.Forbidden, """{"error": {"status": 403, "message": "Restricted"}}""",
        StreamingStatus.Restricted)]
    [TestCase(HttpStatusCode.NotFound, """{"error": {"status": 404, "reason": "NO_ACTIVE_DEVICE"}}""",
        StreamingStatus.NoActiveDevice)]
    [TestCase(HttpStatusCode.NotFound, """{"error": {"status": 404}}""", StreamingStatus.NotFound)]
    [TestCase(HttpStatusCode.BadGateway, "bad gateway", StreamingStatus.Unavailable)]
    public async Task SendAsync_SpotifyRefuses_TellsWhy(HttpStatusCode status, string body, StreamingStatus expected)
    {
        _harness.IssueTokens();
        _harness.OnApi("me/player/pause", body, status);

        StreamingResult<StreamingDone> result = await Remote().SendAsync(
            _profile,
            new SpotifyCommand(SpotifyCommandType.Pause));

        result.Status.Should().Be(expected);
    }

    [Test]
    public async Task SendAsync_RateLimited_PassesTheWaitOn()
    {
        _harness.IssueTokens();
        _harness.OnApi(
            "me/player/next",
            _ =>
            {
                HttpResponseMessage response = StreamingHarness.Json("{}", HttpStatusCode.TooManyRequests);
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(
                    TimeSpan.FromSeconds(7));
                return response;
            });

        StreamingResult<StreamingDone> result = await Remote().SendAsync(
            _profile,
            new SpotifyCommand(SpotifyCommandType.Next));

        result.Status.Should().Be(StreamingStatus.RateLimited);
        result.RetryAfter.Should().Be(TimeSpan.FromSeconds(7));
    }

    [Test]
    public async Task SendAsync_PlayContext_SendsTheContextAndTheSongToStartWith()
    {
        _harness.IssueTokens();
        _harness.OnApi("me/player/play", _ => new HttpResponseMessage(HttpStatusCode.NoContent));

        StreamingResult<StreamingDone> result = await Remote().SendAsync(
            _profile,
            new SpotifyCommand(
                SpotifyCommandType.Play,
                DeviceId: "dev 1",
                ContextUri: "spotify:album:a1",
                OffsetUri: "spotify:track:t2"));

        result.IsDone.Should().BeTrue();
        (HttpMethod method, string path, string body) = _harness.ApiCalls.Single();
        method.Should().Be(HttpMethod.Put);
        path.Should().Be("/v1/me/player/play?device_id=dev%201");
        using var json = JsonDocument.Parse(body);
        json.RootElement.GetProperty("context_uri").GetString().Should().Be("spotify:album:a1");
        json.RootElement.GetProperty("offset").GetProperty("uri").GetString().Should().Be("spotify:track:t2");
        json.RootElement.TryGetProperty("uris", out _).Should().BeFalse();
    }

    [Test]
    public async Task SendAsync_ResumeSeekVolumeAndTransfer_UseTheirEndpoints()
    {
        _harness.IssueTokens();
        foreach (string path in (string[])["me/player/play", "me/player/seek", "me/player/volume", "me/player"])
        {
            _harness.OnApi(path, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        }

        await Remote().SendAsync(_profile, new SpotifyCommand(SpotifyCommandType.Play));
        await Remote().SendAsync(
            _profile,
            new SpotifyCommand(SpotifyCommandType.Seek, Position: TimeSpan.FromSeconds(90.5)));
        await Remote().SendAsync(_profile, new SpotifyCommand(SpotifyCommandType.Volume, VolumePercent: 35));
        await Remote().SendAsync(
            _profile,
            new SpotifyCommand(SpotifyCommandType.Transfer, DeviceId: "dev2", Play: true));

        _harness.ApiCalls.Select(call => $"{call.Method} {call.PathAndQuery} {call.Body}").Should().Equal(
            "PUT /v1/me/player/play ",
            "PUT /v1/me/player/seek?position_ms=90500 ",
            "PUT /v1/me/player/volume?volume_percent=35 ",
            """PUT /v1/me/player {"device_ids":["dev2"],"play":true}""");
    }

    [Test]
    public async Task GetPlaylistTracksAsync_Page_ReadsTheSongsAndSkipsRemovedOnes()
    {
        _harness.IssueTokens();
        _harness.OnApi(
            "playlists/list1/items",
            """
            {"offset": 50, "limit": 50, "total": 53, "items": [
              {"item": {"id": "t1", "uri": "spotify:track:t1", "name": "New", "artists": [], "album": {"name": "A"}}},
              {"track": {"id": "t2", "uri": "spotify:track:t2", "name": "Old", "is_playable": false}},
              {"item": null},
              {"item": {"id": "e1", "uri": "spotify:episode:e1", "name": "Episode", "show": {"name": "Show",
                "images": [{"url": "http://insecure/image", "width": 300}]}}}
            ]}
            """);

        StreamingResult<SpotifyPage<SpotifyTrack>> result = await Remote().GetPlaylistTracksAsync(
            _profile,
            "list1",
            50,
            50);

        SpotifyPage<SpotifyTrack> page = result.Value!;
        page.Items.Select(track => track.Name).Should().Equal("New", "Old", "Episode");
        page.Items[1].IsPlayable.Should().BeFalse();
        page.Items[2].Artists.Should().Equal("Show");
        page.Items[2].Image.Should().BeNull();
        (page.Offset, page.Total).Should().Be((50, 53));
        _harness.ApiCalls.Single().PathAndQuery.Should()
            .Be("/v1/playlists/list1/items?offset=50&limit=50&additional_types=track,episode");
    }

    [Test]
    public async Task GetPlaylistsAsync_CurrentAndEarlierNames_ReadTheNumberOfSongs()
    {
        _harness.IssueTokens();
        _harness.OnApi(
            "me/playlists",
            """
            {"offset": 0, "limit": 2, "total": 2, "items": [
              {"id": "p1", "uri": "spotify:playlist:p1", "name": "Mine", "owner": {"display_name": "Anna"},
                "items": {"total": 12}},
              {"id": "p2", "uri": "spotify:playlist:p2", "name": "Followed", "owner": {"id": "bob"},
                "tracks": {"total": 3}}
            ]}
            """);

        SpotifyPage<SpotifyPlaylist> page = (await Remote().GetPlaylistsAsync(_profile, 0, 80)).Value!;

        page.Items.Select(playlist => (playlist.Owner, playlist.TrackCount))
            .Should().Equal(("Anna", 12), ("bob", 3));
        _harness.ApiCalls.Single().PathAndQuery.Should().Be("/v1/me/playlists?offset=0&limit=50");
    }

    [Test]
    public async Task GetAlbumTracksAsync_Album_GivesEverySongTheNameAndArtworkOfTheAlbum()
    {
        _harness.IssueTokens();
        _harness.OnApi(
            "albums/a1",
            """
            {"id": "a1", "uri": "spotify:album:a1", "name": "Solutions", "release_date": "2019-07-12",
              "total_tracks": 2, "images": [{"url": "https://i.scdn.co/a1", "width": 640}]}
            """);
        _harness.OnApi(
            "albums/a1/tracks",
            """
            {"offset": 0, "limit": 50, "total": 1, "items": [
              {"id": "t1", "uri": "spotify:track:t1", "name": "Blood in the Cut", "artists": [{"name": "K.Flay"}]}
            ]}
            """);

        SpotifyPage<SpotifyTrack> page = (await Remote().GetAlbumTracksAsync(_profile, "a1", 0, 50)).Value!;

        page.Items.Single().Album.Should().Be("Solutions");
        page.Items.Single().Image!.Url.Should().Be("https://i.scdn.co/a1");
    }

    [Test]
    public async Task GetSavedAlbumsAsync_Page_ReadsTheYear()
    {
        _harness.IssueTokens();
        _harness.OnApi(
            "me/albums",
            """
            {"items": [{"added_at": "2026-01-01T00:00:00Z", "album": {"id": "a1", "uri": "spotify:album:a1",
              "name": "Solutions", "release_date": "2019", "total_tracks": 12, "artists": [{"name": "K.Flay"}]}}]}
            """);

        SpotifyAlbum album = (await Remote().GetSavedAlbumsAsync(_profile, 0, 50)).Value!.Items.Single();

        (album.Year, album.TrackCount).Should().Be((2019, 12));
        album.Artists.Should().Equal("K.Flay");
    }

    private ISpotifyRemote Remote()
    {
        return _harness.Get<ISpotifyRemote>();
    }
}
