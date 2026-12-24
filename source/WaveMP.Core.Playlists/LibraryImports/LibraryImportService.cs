using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Names;
using WaveMP.Core.Playlists.Options;
using WaveMP.Core.Playlists.Playlists;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Playlists.LibraryImports;

internal sealed class LibraryImportService(
    IPlaylistRepository playlists,
    IWantedTrackRepository wantedTracks,
    IPlaylistService playlistService,
    ILibraryImportRepository libraryImports,
    TimeProvider timeProvider,
    IOptions<PlaylistOptions> options,
    ILogger<LibraryImportService> logger) : ILibraryImportService
{
    /// <summary>
    /// How often the playlists are stored again when a song they found was removed or attached in the meantime.
    /// </summary>
    private const int Attempts = 3;

    private readonly ImportedSongResolver _resolver = new(wantedTracks, timeProvider);
    private readonly ImportedPlaylistStore _store = new(playlists, wantedTracks, playlistService, logger);

    public async Task<LibraryImportSummary> PreviewAsync(
        LibraryImportRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Read read = ReadFile(request.Content);
        if (read.Status != LibraryImportStatus.Ok)
        {
            return LibraryImportSummary.Of(read.Status);
        }

        Plan plan = await PlanAsync(request, read, cancellationToken);
        return plan.TooManyPlays ? LibraryImportSummary.Of(LibraryImportStatus.TooLarge) : plan.Summary;
    }

    public async Task<LibraryImportSummary> ImportAsync(
        LibraryImportRequest request,
        LibraryImportParts parts,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(parts);
        Read read = ReadFile(request.Content);
        if (read.Status != LibraryImportStatus.Ok)
        {
            return LibraryImportSummary.Of(read.Status);
        }

        Plan plan = await PlanAsync(request, read, cancellationToken);
        if (plan.TooManyPlays)
        {
            return LibraryImportSummary.Of(LibraryImportStatus.TooLarge);
        }

        bool datesAdded = parts.DatesAdded && request.MayChangeDatesAdded;
        List<ImportedTrackValues> values = [.. plan.Values
            .Select(value => value with
            {
                Rating = parts.Ratings ? value.Rating : null,
                PlayCount = parts.Plays ? value.PlayCount : null,
                LastPlayedAt = parts.Plays ? value.LastPlayedAt : null,
                AddedAt = datesAdded ? value.AddedAt : null,
            })
            .Where(value => value.Rating is not null || value.PlayCount is not null || value.AddedAt is not null)];
        LibraryImportChange change = values.Count == 0
            ? new LibraryImportChange(0, 0, 0)
            : await libraryImports.ApplyAsync(request.UserId, values, timeProvider.GetUtcNow(), cancellationToken);

        IReadOnlyList<LibraryImportPlaylist> playlistResults = parts.Playlists
            ? await StorePlaylistsAsync(request, read, plan, cancellationToken)
            : [.. plan.Summary.Playlists.Select(playlist => playlist.Status == LibraryImportPlaylistStatus.New
                ? playlist with { Status = LibraryImportPlaylistStatus.Skipped }
                : playlist)];

        logger.LogInformation(
            "Library file imported: {Matched} of {Songs} songs found, {Ratings} ratings, {Plays} plays, "
            + "{DatesAdded} dates added, {Playlists} playlists",
            plan.Summary.MatchedCount,
            plan.Summary.SongCount,
            change.Ratings,
            change.Plays,
            change.DatesAdded,
            playlistResults.Count(playlist => playlist.Status == LibraryImportPlaylistStatus.Imported));
        return plan.Summary with
        {
            NewRatingCount = change.Ratings,
            PlayedSongCount = parts.Plays ? plan.Summary.PlayedSongCount : 0,
            PlayCount = change.Plays,
            EarlierDateAddedCount = change.DatesAdded,
            Playlists = playlistResults,
        };
    }

    /// <summary>
    /// Reads the songs and playlists of the file with the songs cleaned like tags; a song without title is left out.
    /// </summary>
    private Read ReadFile(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        string text = ImportTexts.Decode(content);
        if (!AppleMusicLibraryParser.Recognizes(text) || AppleMusicLibraryParser.ParseLibrary(text) is not { } library)
        {
            return new Read(LibraryImportStatus.Unrecognized, [], []);
        }

        List<AppleMusicTrack> tracks = [.. library.Tracks
            .Select(track => ImportedPlaylistStore.Clean(track.Song) is { } song ? track with { Song = song } : null)
            .OfType<AppleMusicTrack>()];
        if (tracks.Count == 0)
        {
            return new Read(LibraryImportStatus.Empty, [], []);
        }

        if (tracks.Count > options.Value.MaxLibraryImportSongs)
        {
            return new Read(LibraryImportStatus.TooLarge, [], []);
        }

        return new Read(LibraryImportStatus.Ok, tracks, library.Playlists);
    }

    /// <summary>
    /// Finds the songs in the library and works out what the import takes over.
    /// </summary>
    private async Task<Plan> PlanAsync(LibraryImportRequest request, Read read, CancellationToken cancellationToken)
    {
        PlaylistOptions limits = options.Value;
        Dictionary<long, SongResolution> resolved = await ResolveAsync(read.Tracks, cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();

        List<AppleMusicTrack> music = [.. read.Tracks.Where(track => track.IsMusic)];
        List<(AppleMusicTrack Track, Guid TrackId)> matched = [.. music
            .Where(track => resolved[track.Id].Status == SongImportStatus.InLibrary)
            .Select(track => (track, resolved[track.Id].TrackId!.Value))];
        List<AppleMusicTrack> unmatched = [.. music
            .Where(track => resolved[track.Id].Status != SongImportStatus.InLibrary)];

        // Several songs of the file may be one song of the library (e.g. the same song twice in the other library).
        List<ImportedTrackValues> values = [.. matched
            .GroupBy(item => item.TrackId)
            .Select(group => ValuesOf(group.Key, [.. group.Select(item => item.Track)], now))];
        var states = (await libraryImports.ListTrackStatesAsync(
                request.UserId,
                [.. values.Select(value => value.TrackId)],
                cancellationToken))
            .ToDictionary(state => state.TrackId);
        values = [.. values.Where(value => states.ContainsKey(value.TrackId))];

        long plays = values.Sum(value => (long)(value.PlayCount ?? 0));
        IReadOnlyList<LibraryImportPlaylist> playlistPlan = await PlanPlaylistsAsync(
            request.UserId,
            read,
            resolved,
            cancellationToken);
        LibraryImportSummary summary = new(
            LibraryImportStatus.Ok,
            music.Count,
            matched.Count,
            unmatched.Count,
            [.. unmatched
                .Select(track => track.Song)
                .OrderBy(song => song.Artists.FirstOrDefault() ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(song => song.Title, StringComparer.OrdinalIgnoreCase)
                .Take(limits.MaxListedUnmatchedSongs)],
            values.Count(value => value.Rating is not null),
            values.Count(value => value.Rating is not null && states[value.TrackId].Rating is null),
            values.Count(value => value.PlayCount > 0),
            (int)Math.Min(plays, int.MaxValue),
            values.Count(value => value.AddedAt is { } added && added < states[value.TrackId].FirstSeenAt),
            request.MayChangeDatesAdded,
            playlistPlan);
        return new Plan(summary, values, plays > limits.MaxLibraryImportPlays);
    }

    /// <summary>
    /// The values of the file for a song of the library: the best rating, the sum of the plays at the last of them,
    /// the earliest date added. A play without date counts at the date added, else now; a date in the future counts
    /// as now.
    /// </summary>
    private static ImportedTrackValues ValuesOf(Guid trackId, List<AppleMusicTrack> tracks, DateTimeOffset now)
    {
        int? rating = tracks.Max(track => track.Rating);
        long playCount = tracks.Sum(track => (long)track.PlayCount);
        DateTimeOffset? added = tracks.Min(track => track.AddedAt);
        DateTimeOffset? lastPlayed = tracks.Where(track => track.PlayCount > 0).Max(track => track.LastPlayedAt)
            ?? added
            ?? now;
        return new ImportedTrackValues(
            trackId,
            rating,
            (int)Math.Min(playCount, int.MaxValue),
            lastPlayed > now ? now : lastPlayed,
            added > now ? now : added);
    }

    /// <summary>
    /// What the import does with each playlist of the file, in its order: a playlist whose name the profile has
    /// already is left out, as are playlists beyond the limits of an import of playlists.
    /// </summary>
    private async Task<IReadOnlyList<LibraryImportPlaylist>> PlanPlaylistsAsync(
        Guid userId,
        Read read,
        Dictionary<long, SongResolution> resolved,
        CancellationToken cancellationToken)
    {
        PlaylistOptions limits = options.Value;
        HashSet<string> existing = read.Playlists.Count == 0
            ? []
            : [.. await libraryImports.ListPlaylistNamesAsync(userId, cancellationToken)];
        List<LibraryImportPlaylist> result = [];
        int playlistCount = 0;
        int songCount = 0;
        foreach ((string name, List<long> trackIds) in PlaylistsOf(read))
        {
            int inLibrary = trackIds.Count(id => resolved[id].Status == SongImportStatus.InLibrary);
            LibraryImportPlaylistStatus status;
            if (existing.Contains(PlaylistNames.ToNormalized(name)))
            {
                status = LibraryImportPlaylistStatus.Exists;
            }
            else if (trackIds.Count > limits.MaxEntries
                || playlistCount + 1 > limits.MaxImportPlaylists
                || songCount + trackIds.Count > limits.MaxImportSongs)
            {
                status = LibraryImportPlaylistStatus.TooLarge;
            }
            else
            {
                status = LibraryImportPlaylistStatus.New;
                playlistCount++;
                songCount += trackIds.Count;
            }

            result.Add(new LibraryImportPlaylist(name, status, trackIds.Count, inLibrary, trackIds.Count - inLibrary));
        }

        return result;
    }

    /// <summary>
    /// Creates the playlists the plan marks as new, all or none; a song the library does not have becomes a wanted
    /// song. The songs are found again if one of them was removed or attached in the meantime.
    /// </summary>
    private async Task<IReadOnlyList<LibraryImportPlaylist>> StorePlaylistsAsync(
        LibraryImportRequest request,
        Read read,
        Plan plan,
        CancellationToken cancellationToken)
    {
        List<(string Name, List<long> TrackIds)> all = [.. PlaylistsOf(read)];
        List<int> chosen = [.. Enumerable.Range(0, all.Count)
            .Where(index => plan.Summary.Playlists[index].Status == LibraryImportPlaylistStatus.New)];
        if (chosen.Count == 0)
        {
            return plan.Summary.Playlists;
        }

        var tracks = read.Tracks.ToDictionary(track => track.Id);
        List<(string Name, ImportedPlaylist Playlist)> named = [.. chosen.Select(index => (
            all[index].Name,
            new ImportedPlaylist(all[index].Name, [.. all[index].TrackIds.Select(id => tracks[id].Song)])))];
        for (int attempt = 1; ; attempt++)
        {
            Dictionary<long, SongResolution> resolved = await ResolveAsync(read.Tracks, cancellationToken);
            List<SongResolution> songs = [.. chosen
                .SelectMany(index => all[index].TrackIds.Select(id => resolved[id]))];
            PlaylistImportResult? stored = await _store.StoreAsync(
                request.UserId,
                named,
                songs,
                new Dictionary<ImportedPlaylistSource, LinkedPlaylistRow>(),
                timeProvider.GetUtcNow(),
                cancellationToken);
            if (stored is not null)
            {
                List<LibraryImportPlaylist> result = [.. plan.Summary.Playlists];
                for (int position = 0; position < chosen.Count && position < stored.Playlists.Count; position++)
                {
                    ImportedPlaylistResult created = stored.Playlists[position];
                    result[chosen[position]] = result[chosen[position]] with
                    {
                        Status = LibraryImportPlaylistStatus.Imported,
                        InLibraryCount = created.InLibrary,
                        WantedCount = created.Wanted,
                        PlaylistId = created.Playlist.Playlist.Id,
                    };
                }

                return result;
            }

            if (attempt == Attempts)
            {
                throw new InvalidOperationException(
                    "The songs of the library import kept changing while it was stored; "
                    + "its playlists were not stored.");
            }

            logger.LogInformation("Songs of a library import changed while it was stored; it is tried again");
        }
    }

    /// <summary>
    /// The playlists of the file with valid names and only the songs the import read.
    /// </summary>
    private static IEnumerable<(string Name, List<long> TrackIds)> PlaylistsOf(Read read)
    {
        HashSet<long> known = [.. read.Tracks.Select(track => track.Id)];
        foreach (AppleMusicPlaylist playlist in read.Playlists)
        {
            List<long> trackIds = [.. playlist.TrackIds.Where(known.Contains)];
            if (trackIds.Count > 0
                && PlaylistNames.TryNormalize(PlaylistFileReader.PlaylistNameOf(playlist.Name), out string name))
            {
                yield return (name, trackIds);
            }
        }
    }

    /// <summary>
    /// Each song of the file in the library, by the path of its file, else by title, artist and duration.
    /// </summary>
    private async Task<Dictionary<long, SongResolution>> ResolveAsync(
        IReadOnlyList<AppleMusicTrack> tracks,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<SongResolution> resolved = await _resolver.ResolveAsync(
            [.. tracks.Select(track => track.Song)],
            false,
            cancellationToken);
        Dictionary<long, SongResolution> result = [];
        for (int index = 0; index < tracks.Count; index++)
        {
            result[tracks[index].Id] = resolved[index];
        }

        return result;
    }

    private sealed record Read(
        LibraryImportStatus Status,
        IReadOnlyList<AppleMusicTrack> Tracks,
        IReadOnlyList<AppleMusicPlaylist> Playlists);

    /// <param name="Summary">What the import takes over.</param>
    /// <param name="Values">The values of the songs of the library that exist.</param>
    /// <param name="TooManyPlays">Whether the file has more plays than an import takes.</param>
    private sealed record Plan(LibraryImportSummary Summary, List<ImportedTrackValues> Values, bool TooManyPlays);
}
