using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WaveMP.Core.StreamingServices.MediaServers;
using WaveMP.Core.StreamingServices.MediaServers.Models;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Testing.Http;

namespace WaveMP.Core.StreamingServices.Tests.MediaServers;

/// <summary>
/// The limits of the requests to media servers against servers that never finish: an answer that is sent slowly ends
/// with the time limit of the request, and a playlist whose pages never end counts as too large.
/// </summary>
[TestFixture]
public class MediaServerLimitsTests
{
    /// <summary>
    /// The longest a test waits; the requests end far earlier with their limits.
    /// </summary>
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(60);

    [Test]
    public async Task GetAsync_BodyThatNeverEnds_IsUnavailableAfterTheTimeLimit()
    {
        using EndlessBodyHandler handler = new();
        using HttpClient client = MediaServerHttp.CreateClient(handler);
        client.Timeout = TimeSpan.FromMilliseconds(500);
        MediaServerHttp http = new(client, NullLogger<MediaServerHttp>.Instance);

        MediaServerResponse response = await http.GetAsync(
                MediaServerKind.Plex,
                new Uri("http://plex.home:32400/"),
                new Dictionary<string, string>(),
                CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(20));

        response.Outcome.Should().Be(MediaServerOutcome.Unavailable);
    }

    [Test]
    public async Task PlexReadPlaylistAsync_PagesThatNeverEnd_IsTooLarge()
    {
        using SimulatedWebHandler web = new();
        web.On(
            url => url.AbsolutePath == "/playlists/7",
            _ => Json(new
            {
                MediaContainer = new
                {
                    Metadata = new[] { new { ratingKey = "7", title = "Endless", playlistType = "audio" } },
                },
            }));
        object[] page = [.. Enumerable.Range(0, PlexClient.PageSize)
            .Select(index => new { ratingKey = $"e{index}", title = "Clip", type = "clip" })];
        web.On(
            url => url.AbsolutePath == "/playlists/7/items",
            _ => Json(new { MediaContainer = new { size = page.Length, Metadata = page } }));
        PlexClient plex = new(Http(web));
        using CancellationTokenSource patience = new(_patience);

        StreamingResult<MediaServerPlaylistSongs> result = await plex.ReadPlaylistAsync(
            Credential(MediaServerKind.Plex, "http://plex.home:32400/"),
            "7",
            100_000,
            patience.Token);

        result.Status.Should().Be(StreamingStatus.Done);
        result.Value!.TooLarge.Should().BeTrue();
        web.Requests.Count.Should().BeLessThanOrEqualTo(100_000 / PlexClient.PageSize + 2);
    }

    [Test]
    public async Task JellyfinReadPlaylistAsync_PagesThatNeverEnd_IsTooLarge()
    {
        using SimulatedWebHandler web = new();
        web.On(
            url => url.AbsolutePath == "/Items/p1",
            _ => Json(new { Id = "p1", Name = "Endless", Type = "Playlist" }));
        object[] page = [.. Enumerable.Range(0, JellyfinClient.PageSize)
            .Select(index => new { Id = $"v{index}", Name = "Clip", Type = "Video" })];
        web.On(
            url => url.AbsolutePath == "/Playlists/p1/Items",
            _ => Json(new { Items = page, TotalRecordCount = 1_000_000_000 }));
        JellyfinClient jellyfin = new(Http(web), MediaServerKind.Jellyfin);
        using CancellationTokenSource patience = new(_patience);

        StreamingResult<MediaServerPlaylistSongs> result = await jellyfin.ReadPlaylistAsync(
            Credential(MediaServerKind.Jellyfin, "http://jellyfin.home:8096/"),
            "p1",
            100_000,
            patience.Token);

        result.Status.Should().Be(StreamingStatus.Done);
        result.Value!.TooLarge.Should().BeTrue();
        web.Requests.Count.Should().BeLessThanOrEqualTo(100_000 / JellyfinClient.PageSize + 2);
    }

    private static MediaServerHttp Http(HttpMessageHandler handler)
    {
        return new MediaServerHttp(MediaServerHttp.CreateClient(handler), NullLogger<MediaServerHttp>.Instance);
    }

    private static MediaServerCredential Credential(MediaServerKind kind, string address)
    {
        return new MediaServerCredential(kind, new Uri(address), "key", null, "anna", "u1", "Home", "0123456789abcdef");
    }

    private static HttpResponseMessage Json(object body)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>
    /// Answers with the headers at once and then sends a byte of the body every 100 milliseconds, forever.
    /// </summary>
    private sealed class EndlessBodyHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            StreamContent content = new(new DrippingStream());
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }

    private sealed class DrippingStream : Stream
    {
        private bool _opened;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return ReadAsync(buffer, offset, count).GetAwaiter().GetResult();
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
            buffer.Span[0] = _opened ? (byte)' ' : (byte)'[';
            _opened = true;
            return 1;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
