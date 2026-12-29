using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.OnlineMetadata.Options;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;

namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// Calls <c>GET ws/2/recording</c>, <c>ws/2/release-group</c>, <c>ws/2/artist</c> and <c>ws/2/genre/all</c> of
/// MusicBrainz at the address of the settings, through the queue of MusicBrainz, for the lookup of genres. The answers
/// are read leniently: genres without a name are skipped.
/// </summary>
internal sealed class MusicBrainzGenreClient(
    OnlineRequestSender sender,
    ISettingsSnapshot<OnlineMetadataSettings> settings,
    IOptions<OnlineMetadataOptions> options,
    ILogger<MusicBrainzGenreClient> logger) : IMusicBrainzGenreClient
{
    /// <summary>
    /// Most genres of MusicBrainz that are read from the list of all genres.
    /// </summary>
    internal const int MaxGenreNames = 20_000;

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public async Task<OnlineResponse<IReadOnlyList<MusicBrainzRecording>>> SearchRecordingsAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        Uri url = MusicBrainzClient.SearchUrl(
            settings.Current.MusicBrainzUrl,
            "recording",
            query,
            Math.Clamp(options.Value.SearchLimit, 1, 100));
        OnlineResponse<MusicBrainzRecordingList> response = await GetAsync<MusicBrainzRecordingList>(
            url,
            cancellationToken);
        if (!response.IsFound)
        {
            // A search that finds nothing is an empty list; 404 only comes from a wrong address.
            return response.Status == OnlineStatus.NotFound
                ? OnlineResponse<IReadOnlyList<MusicBrainzRecording>>.Failed(OnlineStatus.Unavailable)
                : OnlineResponse<IReadOnlyList<MusicBrainzRecording>>.Failed(response);
        }

        return OnlineResponse<IReadOnlyList<MusicBrainzRecording>>.Found(response.Value.Recordings);
    }

    public async Task<OnlineResponse<MusicBrainzRecordingGenres>> GetRecordingAsync(
        Guid recordingId,
        CancellationToken cancellationToken = default)
    {
        Uri url = LookupUrl(
            settings.Current.MusicBrainzUrl,
            "recording",
            recordingId,
            "genres+artist-credits+releases+release-groups");
        OnlineResponse<RecordingAnswer> response = await GetAsync<RecordingAnswer>(url, cancellationToken);
        if (!response.IsFound)
        {
            return OnlineResponse<MusicBrainzRecordingGenres>.Failed(response);
        }

        RecordingAnswer recording = response.Value;
        Guid[] releaseGroups =
        [
            .. recording.Releases
                .Select(release => release.ReleaseGroup?.Id ?? Guid.Empty)
                .Where(id => id != Guid.Empty)
                .Distinct(),
        ];
        Guid[] artists =
        [
            .. recording.ArtistCredit
                .Select(credit => credit.Artist?.Id ?? Guid.Empty)
                .Where(id => id != Guid.Empty)
                .Distinct(),
        ];
        return OnlineResponse<MusicBrainzRecordingGenres>.Found(new MusicBrainzRecordingGenres(
            recording.Id == Guid.Empty ? recordingId : recording.Id,
            GenresOf(recording.Genres),
            releaseGroups,
            artists));
    }

    public Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetReleaseGroupGenresAsync(
        Guid releaseGroupId,
        CancellationToken cancellationToken = default)
    {
        return GetGenresAsync("release-group", releaseGroupId, cancellationToken);
    }

    public Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetArtistGenresAsync(
        Guid artistId,
        CancellationToken cancellationToken = default)
    {
        return GetGenresAsync("artist", artistId, cancellationToken);
    }

    public async Task<OnlineResponse<IReadOnlyList<string>>> GetGenreNamesAsync(
        CancellationToken cancellationToken = default)
    {
        Uri url = new($"{settings.Current.MusicBrainzUrl.TrimEnd('/')}/ws/2/genre/all?fmt=txt");
        OnlineResponse<byte[]> response = await SendAsync(url, cancellationToken);
        if (!response.IsFound)
        {
            return response.Status == OnlineStatus.NotFound
                ? OnlineResponse<IReadOnlyList<string>>.Failed(OnlineStatus.Unavailable)
                : OnlineResponse<IReadOnlyList<string>>.Failed(response);
        }

        string[] names =
        [
            .. Encoding.UTF8.GetString(response.Value)
                .Split('\n')
                .Select(line => line.Trim())
                .Where(line => line.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .Take(MaxGenreNames),
        ];

        // A text that is no list (e.g. the JSON of an error page) is no genre list.
        return names.Length == 0 || names[0].StartsWith('{')
            ? OnlineResponse<IReadOnlyList<string>>.Failed(OnlineStatus.Unavailable)
            : OnlineResponse<IReadOnlyList<string>>.Found(names);
    }

    /// <summary>
    /// The address of a lookup: <c>{base}/ws/2/{entity}/{id}?inc=…&amp;fmt=json</c>.
    /// </summary>
    internal static Uri LookupUrl(string baseUrl, string entity, Guid id, string include)
    {
        return new Uri(string.Create(
            CultureInfo.InvariantCulture,
            $"{baseUrl.TrimEnd('/')}/ws/2/{entity}/{id:D}?inc={include}&fmt=json"));
    }

    /// <summary>
    /// The genres with a name, the most voted first; genres with the same number of votes keep their order.
    /// </summary>
    internal static IReadOnlyList<OnlineGenre> GenresOf(IReadOnlyList<GenreAnswer> genres)
    {
        return
        [
            .. genres
                .Where(genre => !string.IsNullOrWhiteSpace(genre.Name))
                .Select(genre => new OnlineGenre(genre.Name!.Trim(), Math.Max(0, genre.Count)))
                .OrderByDescending(genre => genre.Count),
        ];
    }

    private async Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetGenresAsync(
        string entity,
        Guid id,
        CancellationToken cancellationToken)
    {
        Uri url = LookupUrl(settings.Current.MusicBrainzUrl, entity, id, "genres");
        OnlineResponse<EntityAnswer> response = await GetAsync<EntityAnswer>(url, cancellationToken);
        if (response.Status == OnlineStatus.NotFound)
        {
            return OnlineResponse<IReadOnlyList<OnlineGenre>>.Found([]);
        }

        return response.IsFound
            ? OnlineResponse<IReadOnlyList<OnlineGenre>>.Found(GenresOf(response.Value.Genres))
            : OnlineResponse<IReadOnlyList<OnlineGenre>>.Failed(response);
    }

    private Task<OnlineResponse<byte[]>> SendAsync(Uri url, CancellationToken cancellationToken)
    {
        return sender.SendAsync(
            new OnlineRequest(url, OnlineGate.GenreLookup, MusicBrainzClient.MaxAnswerBytes) { Queued = true },
            cancellationToken);
    }

    private async Task<OnlineResponse<T>> GetAsync<T>(Uri url, CancellationToken cancellationToken)
        where T : class
    {
        OnlineResponse<byte[]> response = await SendAsync(url, cancellationToken);
        if (!response.IsFound)
        {
            return OnlineResponse<T>.Failed(response);
        }

        try
        {
            T? value = JsonSerializer.Deserialize<T>(response.Value, _jsonOptions);
            return value is null ? OnlineResponse<T>.Failed(OnlineStatus.Unavailable) : OnlineResponse<T>.Found(value);
        }
        catch (JsonException)
        {
            logger.LogWarning("The answer of MusicBrainz for the lookup of genres cannot be read");
            return OnlineResponse<T>.Failed(OnlineStatus.Unavailable);
        }
    }

    internal sealed class GenreAnswer
    {
        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("count")]
        public int Count { get; init; }
    }

    private sealed class EntityAnswer
    {
        [JsonPropertyName("genres")]
        public IReadOnlyList<GenreAnswer> Genres { get; init; } = [];
    }

    private sealed class RecordingAnswer
    {
        [JsonPropertyName("id")]
        public Guid Id { get; init; }

        [JsonPropertyName("genres")]
        public IReadOnlyList<GenreAnswer> Genres { get; init; } = [];

        [JsonPropertyName("artist-credit")]
        public IReadOnlyList<CreditAnswer> ArtistCredit { get; init; } = [];

        [JsonPropertyName("releases")]
        public IReadOnlyList<ReleaseAnswer> Releases { get; init; } = [];
    }

    private sealed class CreditAnswer
    {
        [JsonPropertyName("artist")]
        public IdAnswer? Artist { get; init; }
    }

    private sealed class ReleaseAnswer
    {
        [JsonPropertyName("release-group")]
        public IdAnswer? ReleaseGroup { get; init; }
    }

    private sealed class IdAnswer
    {
        [JsonPropertyName("id")]
        public Guid Id { get; init; }
    }
}
