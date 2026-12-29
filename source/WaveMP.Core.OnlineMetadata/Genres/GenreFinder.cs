using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Options;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Data.Texts;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// The order of the lookup (see <see cref="IGenreFinder"/>). A failure of MusicBrainz stops the lookup of the track
/// (<see cref="GenreFindingOutcome.Unavailable"/>), because every other step depends on it; a failure of an optional
/// service only skips its step, and if nothing is found then, the track counts as
/// <see cref="GenreFindingOutcome.Incomplete"/>. The genre is written with the spelling of the genre of the library
/// with the same normalized name, otherwise as the service names it with a capital first letter.
/// </summary>
internal sealed class GenreFinder(
    IMusicBrainzGenreClient musicBrainz,
    IAcoustIdClient acoustId,
    ILastFmTagClient lastFm,
    IDiscogsClient discogs,
    IAudioFingerprinter fingerprinter,
    IMediaFileLocator locator,
    IServiceKeyProvider keys,
    IGenreLookupRepository repository,
    ISettingsSnapshot<LibrarySettings> librarySettings,
    IOptions<GenreLookupOptions> options,
    TimeProvider timeProvider,
    ILogger<GenreFinder> logger) : IGenreFinder
{
    /// <summary>
    /// The key of the kept list of all genres of MusicBrainz.
    /// </summary>
    internal const string GenreListKey = "musicbrainz:genres";

    /// <summary>
    /// Most release groups and artists of one recording whose genres are asked for.
    /// </summary>
    internal const int MaxRelated = 3;

    /// <summary>
    /// Tags of Last.fm that are no genre, also if a list of genres names them some day.
    /// </summary>
    internal static readonly IReadOnlySet<string> IgnoredTags = new HashSet<string>(
        ["seenlive", "favorites", "favourites", "favorite", "favourite", "albumsiown", "love", "awesome", "beautiful",
            "lovedtracks", "mymusic", "spotify", "owned"],
        StringComparer.Ordinal);

    private IMusicBrainzGenreClient MusicBrainz { get; } = musicBrainz;

    private IAcoustIdClient AcoustId { get; } = acoustId;

    private ILastFmTagClient LastFm { get; } = lastFm;

    private IDiscogsClient Discogs { get; } = discogs;

    private IAudioFingerprinter Fingerprinter { get; } = fingerprinter;

    private IMediaFileLocator Locator { get; } = locator;

    private IServiceKeyProvider Keys { get; } = keys;

    private IGenreLookupRepository Repository { get; } = repository;

    private ISettingsSnapshot<LibrarySettings> LibrarySettings { get; } = librarySettings;

    private IOptions<GenreLookupOptions> Options { get; } = options;

    private TimeProvider Clock { get; } = timeProvider;

    private ILogger<GenreFinder> Logger { get; } = logger;

    public async Task<GenreFinding> FindAsync(GenreLookupTrackRow track, CancellationToken cancellationToken = default)
    {
        Lookup lookup = new(this, track, cancellationToken);
        return await lookup.RunAsync();
    }

    /// <summary>
    /// Whether the best results of a search are certainly the song: score at least <paramref name="minScore"/>, the
    /// same title and artist by their normalized names, and, if both are known, a duration within
    /// <see cref="MusicBrainzQuery.DurationTolerance"/>. Returns the first such recording.
    /// </summary>
    internal static MusicBrainzRecording? CertainMatch(
        IReadOnlyList<MusicBrainzRecording> results,
        string title,
        string? artist,
        TimeSpan? duration,
        int minScore)
    {
        string? titleKey = NameKeys.Of(title);
        string? artistKey = NameKeys.Of(artist);
        return results.FirstOrDefault(recording =>
            recording.Id != Guid.Empty
            && recording.Score >= minScore
            && titleKey is not null
            && NameKeys.Of(recording.Title) == titleKey
            && (artistKey is null || ArtistMatches(recording.ArtistCredit, artistKey))
            && (duration is not { } length
                || recording.Length is not { } milliseconds
                || (TimeSpan.FromMilliseconds(milliseconds) - length).Duration()
                    <= MusicBrainzQuery.DurationTolerance));
    }

    /// <summary>
    /// The genre as it is written: the spelling of the library if it has the genre, otherwise the name of the service
    /// with a capital first letter.
    /// </summary>
    internal static string Spelling(string name, string? libraryName)
    {
        if (!string.IsNullOrWhiteSpace(libraryName))
        {
            return libraryName;
        }

        string trimmed = name.Trim();
        return trimmed.Length == 0
            ? trimmed
            : char.ToUpper(trimmed[0], CultureInfo.InvariantCulture) + trimmed[1..];
    }

    private static bool ArtistMatches(IReadOnlyList<MusicBrainzArtistCredit> credits, string artistKey)
    {
        string joined = string.Concat(credits.Select(credit => (credit.Name ?? string.Empty) + credit.JoinPhrase));
        return NameKeys.Of(joined) == artistKey
            || credits.Any(credit => NameKeys.Of(credit.Name) == artistKey);
    }

    private static string CacheKey(string prefix, string value)
    {
        string key = prefix + value;
        return key.Length > OnlineGenreCacheEntry.KeyMaxLength
            ? key[..OnlineGenreCacheEntry.KeyMaxLength]
            : key;
    }

    /// <summary>
    /// The lookup of one track.
    /// </summary>
    private sealed class Lookup(GenreFinder finder, GenreLookupTrackRow track, CancellationToken cancellationToken)
    {
        private readonly GenreLookupOptions _options = finder.Options.Value;
        private readonly IReadOnlySet<string> _placeholders = PlaceholderGenres.KeysOf(finder.LibrarySettings.Current);
        private bool _incomplete;

        public async Task<GenreFinding> RunAsync()
        {
            Identity identity = await IdentifyAsync();
            if (identity.Stop is { } stopped)
            {
                return stopped;
            }

            MusicBrainzRecordingGenres? recording = null;
            if (identity.RecordingId is { } recordingId)
            {
                OnlineResponse<MusicBrainzRecordingGenres> response =
                    await finder.MusicBrainz.GetRecordingAsync(recordingId, cancellationToken);
                if (response.IsFound)
                {
                    recording = response.Value;
                }
                else if (response.Status != OnlineStatus.NotFound)
                {
                    return Stop(response);
                }
            }

            GenreLookupIdentification? how = recording is null ? null : identity.Identification;
            Guid? recordingKey = recording?.Id;

            if (recording is not null)
            {
                if (await ChooseAsync(recording.Genres.Select(genre => genre.Name)) is { } genre)
                {
                    return Found(genre, GenreProposalSource.MusicBrainzRecording, how, recordingKey);
                }

                foreach (Guid releaseGroup in recording.ReleaseGroupIds.Take(MaxRelated))
                {
                    CachedNames names = await CachedAsync(
                        CacheKey("musicbrainz:release-group:", releaseGroup.ToString("D")),
                        async () => Names(await finder.MusicBrainz.GetReleaseGroupGenresAsync(
                            releaseGroup,
                            cancellationToken)));
                    if (names.Stop is { } failed)
                    {
                        return failed;
                    }

                    if (await ChooseAsync(names.Values) is { } groupGenre)
                    {
                        return Found(groupGenre, GenreProposalSource.MusicBrainzReleaseGroup, how, recordingKey);
                    }
                }
            }

            IEnumerable<Guid> artists = recording?.ArtistIds is { Count: > 0 } credited
                ? credited
                : track.ArtistMusicBrainzId is { } tagged ? [tagged] : [];
            foreach (Guid artist in artists.Take(MaxRelated))
            {
                CachedNames names = await CachedAsync(
                    CacheKey("musicbrainz:artist:", artist.ToString("D")),
                    async () => Names(await finder.MusicBrainz.GetArtistGenresAsync(artist, cancellationToken)));
                if (names.Stop is { } failed)
                {
                    return failed;
                }

                if (await ChooseAsync(names.Values) is { } artistGenre)
                {
                    return Found(artistGenre, GenreProposalSource.MusicBrainzArtist, how, recordingKey);
                }
            }

            if (await LastFmAsync() is { } tagged2)
            {
                return tagged2 with { Identification = how, RecordingId = recordingKey };
            }

            if (await DiscogsAsync() is { } released)
            {
                return released with { Identification = how, RecordingId = recordingKey };
            }

            return new GenreFinding(
                _incomplete ? GenreFindingOutcome.Incomplete : GenreFindingOutcome.NotFound,
                Identification: how,
                RecordingId: recordingKey);
        }

        /// <summary>
        /// Step 1: the recording by its id in the tags, a certain search or the fingerprint.
        /// </summary>
        private async Task<Identity> IdentifyAsync()
        {
            if (Guid.TryParse(track.RecordingId, out Guid tagged) && tagged != Guid.Empty)
            {
                return new Identity(tagged, GenreLookupIdentification.MusicBrainzId, null);
            }

            if (!string.IsNullOrWhiteSpace(track.Title) && !string.IsNullOrWhiteSpace(track.ArtistName))
            {
                OnlineResponse<IReadOnlyList<MusicBrainzRecording>> search =
                    await finder.MusicBrainz.SearchRecordingsAsync(
                        MusicBrainzQuery.Recording(track.Title, track.ArtistName, track.AlbumTitle, track.Duration),
                        cancellationToken);
                if (!search.IsFound)
                {
                    return new Identity(null, null, Stop(search));
                }

                if (CertainMatch(search.Value, track.Title, track.ArtistName, track.Duration, _options.MinSearchScore)
                    is { } match)
                {
                    return new Identity(match.Id, GenreLookupIdentification.Search, null);
                }
            }

            return await FingerprintAsync();
        }

        private async Task<Identity> FingerprintAsync()
        {
            if (await KeyAsync(ExternalService.AcoustId) is not { } apiKey
                || !finder.Locator.TryGetFullPath(track.SourceId, track.AudioFilePath, out string fullPath)
                || !File.Exists(fullPath))
            {
                return new Identity(null, null, null);
            }

            if (await finder.Fingerprinter.CreateAsync(fullPath, cancellationToken) is not { } fingerprint)
            {
                return new Identity(null, null, null);
            }

            OnlineResponse<IReadOnlyList<AcoustIdMatch>> matches = await finder.AcoustId.LookUpAsync(
                fingerprint.Fingerprint,
                fingerprint.Duration,
                apiKey,
                cancellationToken);
            if (matches.Status == OnlineStatus.Disabled)
            {
                return new Identity(null, null, new GenreFinding(GenreFindingOutcome.Disabled));
            }

            if (!matches.IsFound)
            {
                _incomplete = true;
                return new Identity(null, null, null);
            }

            Guid? recording = matches.Value
                .Where(match => match.Score >= _options.MinFingerprintScore)
                .SelectMany(match => match.RecordingIds)
                .Select(id => (Guid?)id)
                .FirstOrDefault();
            return recording is { } id
                ? new Identity(id, GenreLookupIdentification.Fingerprint, null)
                : new Identity(null, null, null);
        }

        /// <summary>
        /// Step 3: the top tags at Last.fm of the track, then of the artist, that are genres of MusicBrainz.
        /// </summary>
        private async Task<GenreFinding?> LastFmAsync()
        {
            if (string.IsNullOrWhiteSpace(track.ArtistName)
                || await KeyAsync(ExternalService.LastFm, ServiceKeyField.ApiKey) is not { } apiKey)
            {
                return null;
            }

            CachedNames list = await CachedAsync(
                GenreListKey,
                () => finder.MusicBrainz.GetGenreNamesAsync(cancellationToken));
            if (list.Stop is { Outcome: GenreFindingOutcome.Disabled } disabled)
            {
                return disabled;
            }

            if (list.Stop is not null || list.Values.Count == 0)
            {
                // Without the list of genres, the tags cannot be told apart from opinions.
                _incomplete = true;
                return null;
            }

            Dictionary<string, string> genres = [];
            foreach (string name in list.Values)
            {
                if (NameKeys.Of(name) is { } key)
                {
                    genres.TryAdd(key, name);
                }
            }

            if (!string.IsNullOrWhiteSpace(track.Title))
            {
                OnlineResponse<IReadOnlyList<OnlineGenre>> tags = await finder.LastFm.GetTrackTagsAsync(
                    track.ArtistName,
                    track.Title,
                    apiKey,
                    cancellationToken);
                if (tags.Status == OnlineStatus.Disabled)
                {
                    return new GenreFinding(GenreFindingOutcome.Disabled);
                }

                if (!tags.IsFound)
                {
                    _incomplete = true;
                }
                else if (await ChooseAsync(GenresOf(tags.Value, genres)) is { } genre)
                {
                    return Found(genre, GenreProposalSource.LastFmTrack, null, null);
                }
            }

            string? artistKey = NameKeys.Of(track.ArtistName);
            CachedNames artistTags = await CachedAsync(
                CacheKey("lastfm:artist:", artistKey ?? track.ArtistName),
                async () =>
                {
                    OnlineResponse<IReadOnlyList<OnlineGenre>> response =
                        await finder.LastFm.GetArtistTagsAsync(track.ArtistName, apiKey, cancellationToken);
                    return response.IsFound
                        ? OnlineResponse<IReadOnlyList<string>>.Found(
                            [.. response.Value
                                .Where(tag => tag.Count >= _options.MinTagCount)
                                .Select(tag => tag.Name)])
                        : OnlineResponse<IReadOnlyList<string>>.Failed(response);
                },
                optional: true);
            if (artistTags.Stop is { } stopped)
            {
                return stopped;
            }

            if (await ChooseAsync(GenresOf(artistTags.Values, genres)) is { } artistGenre)
            {
                return Found(artistGenre, GenreProposalSource.LastFmArtist, null, null);
            }

            return null;
        }

        /// <summary>
        /// Step 4: the style, otherwise the genre of the first release at Discogs that has one.
        /// </summary>
        private async Task<GenreFinding?> DiscogsAsync()
        {
            if (string.IsNullOrWhiteSpace(track.ArtistName)
                || string.IsNullOrWhiteSpace(track.Title)
                || await KeyAsync(ExternalService.Discogs) is not { } token)
            {
                return null;
            }

            OnlineResponse<IReadOnlyList<DiscogsRelease>> releases = await finder.Discogs.SearchReleasesAsync(
                track.ArtistName,
                track.Title,
                track.AlbumTitle,
                token,
                cancellationToken);
            if (releases.Status == OnlineStatus.Disabled)
            {
                return new GenreFinding(GenreFindingOutcome.Disabled);
            }

            if (!releases.IsFound)
            {
                _incomplete = true;
                return null;
            }

            foreach (DiscogsRelease release in releases.Value)
            {
                if (await ChooseAsync([.. release.Styles, .. release.Genres]) is { } genre)
                {
                    return Found(genre, GenreProposalSource.Discogs, null, null);
                }
            }

            return null;
        }

        /// <summary>
        /// The tags that are genres of MusicBrainz, named as MusicBrainz names them, in their order.
        /// </summary>
        private IEnumerable<string> GenresOf(IEnumerable<OnlineGenre> tags, IReadOnlyDictionary<string, string> genres)
        {
            return GenresOf(tags.Where(tag => tag.Count >= _options.MinTagCount).Select(tag => tag.Name), genres);
        }

        private static IEnumerable<string> GenresOf(
            IEnumerable<string> tags,
            IReadOnlyDictionary<string, string> genres)
        {
            foreach (string tag in tags)
            {
                if (NameKeys.Of(tag) is { } key
                    && !IgnoredTags.Contains(key)
                    && genres.TryGetValue(key, out string? name))
                {
                    yield return name;
                }
            }
        }

        /// <summary>
        /// The first of the names that is no placeholder genre, in the spelling it is written with.
        /// </summary>
        private async Task<string?> ChooseAsync(IEnumerable<string> names)
        {
            foreach (string name in names)
            {
                if (NameKeys.Of(name) is not { } key || _placeholders.Contains(key) || IgnoredTags.Contains(key))
                {
                    continue;
                }

                string spelled = Spelling(name, await finder.Repository.FindGenreNameAsync(key, cancellationToken));
                if (spelled.Length is > 0 and <= PlaceholderGenres.MaxLength)
                {
                    return spelled;
                }
            }

            return null;
        }

        /// <summary>
        /// The kept answer of a service, or the new answer, which is then kept. A failure of MusicBrainz stops the
        /// lookup; a failure of an optional service only marks it as incomplete.
        /// </summary>
        private async Task<CachedNames> CachedAsync(
            string key,
            Func<Task<OnlineResponse<IReadOnlyList<string>>>> fetch,
            bool optional = false)
        {
            DateTimeOffset now = finder.Clock.GetUtcNow();
            if (await finder.Repository.FindCachedAsync(key, now - _options.CacheDuration, cancellationToken)
                is { } kept)
            {
                return new CachedNames(kept, null);
            }

            OnlineResponse<IReadOnlyList<string>> response = await fetch();
            if (response.IsFound)
            {
                await finder.Repository.SaveCachedAsync(key, response.Value, now, cancellationToken);
                return new CachedNames(response.Value, null);
            }

            if (optional && response.Status != OnlineStatus.Disabled)
            {
                _incomplete = true;
                return new CachedNames([], null);
            }

            return new CachedNames([], Stop(response));
        }

        private async Task<string?> KeyAsync(ExternalService service, ServiceKeyField field = ServiceKeyField.ApiKey)
        {
            ServiceKeyValues? values = await finder.Keys.GetAsync(service, cancellationToken);
            return values?[field] is { Length: > 0 } value ? value : null;
        }

        private static OnlineResponse<IReadOnlyList<string>> Names(OnlineResponse<IReadOnlyList<OnlineGenre>> response)
        {
            return response.IsFound
                ? OnlineResponse<IReadOnlyList<string>>.Found([.. response.Value.Select(genre => genre.Name)])
                : OnlineResponse<IReadOnlyList<string>>.Failed(response);
        }

        private static GenreFinding Found(
            string genre,
            GenreProposalSource source,
            GenreLookupIdentification? identification,
            Guid? recordingId)
        {
            return new GenreFinding(GenreFindingOutcome.Found, genre, source, identification, recordingId);
        }

        private GenreFinding Stop<T>(OnlineResponse<T> response)
        {
            if (response.Status == OnlineStatus.Disabled)
            {
                return new GenreFinding(GenreFindingOutcome.Disabled);
            }

            finder.Logger.LogInformation(
                "MusicBrainz did not answer the lookup of a genre ({Status})",
                response.Status);
            return new GenreFinding(GenreFindingOutcome.Unavailable) { RetryAfter = response.RetryAfter };
        }

        private sealed record Identity(
            Guid? RecordingId,
            GenreLookupIdentification? Identification,
            GenreFinding? Stop);

        private sealed record CachedNames(IReadOnlyList<string> Values, GenreFinding? Stop);
    }
}
