using Microsoft.Extensions.Logging;
using WaveMP.Core.Metadata.Matches;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Scanning.WantedTracks;

/// <summary>
/// Links the songs of the library to the wanted songs without file (see <see cref="WaveMP.Data.Entities.WantedTrack"/>)
/// with the rules of <see cref="SongMatcher"/>:
/// <list type="bullet">
/// <item>A new song of a scan that is exactly a wanted song gets the id of the wanted song (<see cref="ClaimAsync"/>),
/// so the song keeps its id and is in every playlist that wanted it at once; after the folder is written, the entries
/// of the wanted song refer to the track (<see cref="LinkAsync"/>).</item>
/// <item>Any other new or changed song (also one the admin edited) that is exactly a wanted song takes over its
/// entries; one that is only similar is recorded as a possible match for the admin.</item>
/// </list>
/// Linking never fails a scan: a problem is logged and the next scan tries again. Wanted songs marked as "will not be
/// added" are linked like the others. One instance serves one scan or edit; the songs claimed during it are
/// remembered, so two new songs never get the id of the same wanted song.
/// </summary>
public sealed class WantedTrackLinker(
    IWantedTrackRepository wantedTracks,
    TimeProvider timeProvider,
    ILogger<WantedTrackLinker> logger)
{
    private readonly HashSet<Guid> _claimed = [];
    private Dictionary<string, List<(WantedTrackRow Row, SongKeys Keys)>>? _byTitle;

    /// <summary>
    /// The id for a new song of the library: the id of the wanted song it is exactly, which no other track carries
    /// yet, or <c>null</c> for a new id. The wanted songs are loaded once per instance; one wanted later during the
    /// scan is linked by <see cref="LinkAsync"/> instead.
    /// </summary>
    public async Task<Guid?> ClaimAsync(SongValues song, CancellationToken cancellationToken = default)
    {
        try
        {
            _byTitle ??= Index(await wantedTracks.ListOpenAsync(cancellationToken));
            var keys = SongKeys.Of(song);
            List<(WantedTrackRow Row, SongKeys Keys)> candidates = [.. keys.Titles
                .SelectMany(title => _byTitle.GetValueOrDefault(title) ?? [])
                .Where(candidate => !_claimed.Contains(candidate.Row.Id))
                .Distinct()];
            foreach ((WantedTrackRow row, _) in candidates
                .Select(candidate => (candidate.Row, Match: SongMatcher.Compare(candidate.Keys, keys)))
                .Where(candidate => candidate.Match.Kind == SongMatchKind.Exact)
                .OrderBy(candidate => candidate.Row.CreatedAt)
                .ThenBy(candidate => candidate.Row.Id))
            {
                _claimed.Add(row.Id);
                if (!await wantedTracks.TrackExistsAsync(row.Id, cancellationToken))
                {
                    return row.Id;
                }
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The new song {Title} was not compared with the wanted songs", song.Title);
        }

        return null;
    }

    /// <summary>
    /// Links after the folders are written: attaches the wanted songs whose id a new track took over, compares the new
    /// and changed tracks with the wanted songs (exact: the track takes over the entries; similar: a possible match)
    /// and removes the wanted songs no playlist wants any more. With <paramref name="allTracks"/> (a full scan), every
    /// wanted song is also compared with all songs of the library that may be it, but only exact matches are taken,
    /// so a song that a scan stopped before linking is linked by the next one.
    /// </summary>
    public async Task<WantedTrackLinkResult> LinkAsync(
        IReadOnlyCollection<Guid> changedTrackIds,
        bool allTracks = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await LinkInternalAsync(changedTrackIds, allTracks, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The songs of the library were not linked to the wanted songs");
            return WantedTrackLinkResult.None;
        }
    }

    private async Task<WantedTrackLinkResult> LinkInternalAsync(
        IReadOnlyCollection<Guid> changedTrackIds,
        bool allTracks,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        int attached = await wantedTracks.AttachTracksWithTheirIdsAsync(now, cancellationToken);
        IReadOnlyList<WantedTrackRow> open = await wantedTracks.ListOpenAsync(cancellationToken);
        int merged = 0;
        int possible = 0;
        if (open.Count > 0)
        {
            List<(WantedTrackRow Row, SongKeys Keys)> wanted =
                [.. open.Select(row => (row, SongKeys.Of(ValuesOf(row))))];
            IReadOnlyList<LibrarySongRow> changed = await wantedTracks.ListLibrarySongsByIdsAsync(
                changedTrackIds,
                cancellationToken);
            (int changedMerged, List<WantedTrackMatchRow> matches, HashSet<Guid> done) = await CompareAsync(
                wanted,
                changed,
                true,
                now,
                cancellationToken);
            merged += changedMerged;
            possible = await wantedTracks.AddMatchesAsync(matches, cancellationToken);

            if (allTracks)
            {
                List<(WantedTrackRow Row, SongKeys Keys)> rest = [.. wanted.Where(item => !done.Contains(item.Row.Id))];
                IReadOnlyList<LibrarySongRow> library = await wantedTracks.ListLibrarySongsAsync(
                    [.. rest.SelectMany(item => item.Keys.Titles)],
                    [],
                    cancellationToken);
                merged += (await CompareAsync(rest, library, false, now, cancellationToken)).Merged;
            }
        }

        int removed = await wantedTracks.DeleteOrphansAsync(cancellationToken);
        WantedTrackLinkResult result = new(attached + merged, possible, removed);
        if (result.Attached > 0 || result.PossibleMatches > 0 || result.Removed > 0)
        {
            logger.LogInformation(
                "Wanted songs: {Attached} got their song of the library, {Possible} possible matches found, "
                + "{Removed} no longer wanted were removed",
                result.Attached,
                result.PossibleMatches,
                result.Removed);
        }

        return result;
    }

    /// <summary>
    /// Compares the wanted songs with the songs of the library: an exact match takes over the entries of the wanted
    /// song; with <paramref name="withPossible"/>, the similar songs are returned as possible matches. Returns the
    /// number of wanted songs attached and the ids of all wanted songs that were attached.
    /// </summary>
    private async Task<(int Merged, List<WantedTrackMatchRow> Matches, HashSet<Guid> Done)> CompareAsync(
        IReadOnlyList<(WantedTrackRow Row, SongKeys Keys)> wanted,
        IReadOnlyList<LibrarySongRow> songs,
        bool withPossible,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        List<WantedTrackMatchRow> matches = [];
        HashSet<Guid> done = [];
        if (songs.Count == 0)
        {
            return (0, matches, done);
        }

        List<(LibrarySongRow Song, SongKeys Keys)> library = [.. songs.Select(song => (song, SongKeys.Of(new SongValues(
            song.Title,
            song.Artists,
            song.Album,
            song.Duration))))];
        ILookup<string, (LibrarySongRow Song, SongKeys Keys)> byTitle = library
            .SelectMany(item => item.Keys.Titles.Select(title => (title, item)))
            .ToLookup(pair => pair.title, pair => pair.item, StringComparer.Ordinal);
        ILookup<string, (LibrarySongRow Song, SongKeys Keys)> byArtist = library
            .SelectMany(item => item.Keys.Artists.Select(artist => (artist, item)))
            .ToLookup(pair => pair.artist, pair => pair.item, StringComparer.Ordinal);

        int merged = 0;
        foreach ((WantedTrackRow row, SongKeys keys) in wanted)
        {
            IEnumerable<(LibrarySongRow Song, SongKeys Keys)> candidates = keys.Titles
                .SelectMany(title => byTitle[title])
                .Concat(withPossible ? keys.Artists.SelectMany(artist => byArtist[artist]) : [])
                .DistinctBy(item => item.Song.TrackId);
            SongChoice<(LibrarySongRow Song, SongKeys Keys)> choice = SongMatcher.Best(
                keys,
                candidates,
                item => item.Keys,
                item => item.Song.HasAudio);
            if (choice.HasExact)
            {
                (LibrarySongRow Song, SongKeys Keys) exact = choice.Exact;
                WantedTrackAttachStatus status = await wantedTracks.AttachAsync(
                    row.Id,
                    exact.Song.TrackId,
                    now,
                    cancellationToken);
                if (status == WantedTrackAttachStatus.Attached)
                {
                    merged++;
                    done.Add(row.Id);
                }
            }
            else if (withPossible)
            {
                matches.AddRange(choice.Possible.Select(item =>
                    new WantedTrackMatchRow(row.Id, item.Song.Song.TrackId, item.Score, now)));
            }
        }

        return (merged, matches, done);
    }

    private static Dictionary<string, List<(WantedTrackRow Row, SongKeys Keys)>> Index(
        IReadOnlyList<WantedTrackRow> rows)
    {
        Dictionary<string, List<(WantedTrackRow Row, SongKeys Keys)>> byTitle = new(StringComparer.Ordinal);
        foreach (WantedTrackRow row in rows)
        {
            var keys = SongKeys.Of(ValuesOf(row));
            foreach (string title in keys.Titles)
            {
                if (!byTitle.TryGetValue(title, out List<(WantedTrackRow Row, SongKeys Keys)>? list))
                {
                    byTitle[title] = list = [];
                }

                list.Add((row, keys));
            }
        }

        return byTitle;
    }

    /// <summary>
    /// The values of a wanted song as the matcher compares them.
    /// </summary>
    public static SongValues ValuesOf(WantedTrackRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new SongValues(row.Title, row.Artist is null ? [] : [row.Artist], row.Album, row.Duration);
    }
}
