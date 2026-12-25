using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Options;
using WaveMP.Core.StreamingServices.MediaServers.Models;
using WaveMP.Core.StreamingServices.PlaylistImports;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.StreamingServices.MediaServers;

internal sealed class MediaServerPlaylistImportService(
    MediaServerAccess access,
    IPlaylistImportService imports,
    ILibraryImportRepository libraryImports,
    TimeProvider timeProvider,
    IOptions<PlaylistOptions> options,
    ILogger<MediaServerPlaylistImportService> logger) : IMediaServerPlaylistImportService
{
    public async Task<StreamingResult<ServicePlaylistPage>> ListAsync(
        Guid userId,
        MediaServerKind kind,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        offset = Math.Max(0, offset);
        limit = Math.Clamp(limit, 1, IMediaServerPlaylistImportService.MaxPageSize);
        StreamingResult<MediaServerSession> opened = await access.OpenAsync(userId, kind, cancellationToken);
        if (!opened.IsDone)
        {
            return opened.As<ServicePlaylistPage>();
        }

        MediaServerSession session = opened.Value;
        StreamingResult<MediaServerPlaylistPage> page = await access.CheckedAsync(
            session,
            await session.Client.ListPlaylistsAsync(session.Credential, offset, limit, cancellationToken),
            cancellationToken);
        if (!page.IsDone)
        {
            return page.As<ServicePlaylistPage>();
        }

        var sourceIds = page.Value.Items
            .Select(playlist => playlist.Id)
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(
                id => id,
                id => MediaServerAddresses.SourceIdOf(session.Credential.ServerKey, id),
                StringComparer.Ordinal);
        IReadOnlyList<LinkedPlaylistRow> linked = await imports.ListLinkedAsync(
            userId,
            MediaServerKinds.SourceOf(kind),
            [.. sourceIds.Values],
            cancellationToken);
        var bySourceId = linked.ToDictionary(row => row.SourceId, StringComparer.Ordinal);
        List<ServicePlaylist> items = [.. page.Value.Items
            .DistinctBy(playlist => playlist.Id, StringComparer.Ordinal)
            .Select(playlist => new ServicePlaylist(
                playlist.Id,
                ServicePlaylistKind.Playlist,
                playlist.Name,
                playlist.Owner,
                playlist.SongCount,
                null,
                true,
                bySourceId.GetValueOrDefault(sourceIds[playlist.Id])))];
        return StreamingResult<ServicePlaylistPage>.Done(
            new ServicePlaylistPage(items, page.Value.HasNext ? offset + limit : null));
    }

    public async Task<StreamingResult<MediaServerImportPreview>> PreviewAsync(
        Guid userId,
        MediaServerKind kind,
        IReadOnlyList<string> playlistIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playlistIds);
        StreamingResult<Read> read = await ReadAsync(userId, kind, playlistIds, cancellationToken);
        if (!read.IsDone)
        {
            return read.As<MediaServerImportPreview>();
        }

        if (read.Value.TooLarge)
        {
            return StreamingResult<MediaServerImportPreview>.Done(new MediaServerImportPreview(
                PlaylistImportPreview.Of(PlaylistFileStatus.TooLarge),
                MediaServerStatistics.None(kind)));
        }

        List<ImportedPlaylist> playlists = [.. read.Value.Playlists.Select(playlist => new ImportedPlaylist(
            playlist.Songs.Name,
            [.. playlist.Songs.Songs.Select(SongOf)],
            new ImportedPlaylistSource(
                MediaServerKinds.SourceOf(kind),
                MediaServerAddresses.SourceIdOf(read.Value.ServerKey, playlist.Id))))];
        PlaylistImportPreview preview = await imports.PreviewAsync(
            userId,
            MediaServerKinds.FormatOf(kind),
            playlists,
            cancellationToken);
        if (preview.Status != PlaylistFileStatus.Ok)
        {
            return StreamingResult<MediaServerImportPreview>.Done(
                new MediaServerImportPreview(preview, MediaServerStatistics.None(kind)));
        }

        Plan plan = await PlanAsync(userId, kind, read.Value, cancellationToken);
        return StreamingResult<MediaServerImportPreview>.Done(new MediaServerImportPreview(preview, plan.Statistics));
    }

    public async Task<StreamingResult<MediaServerStatisticsResult>> ImportStatisticsAsync(
        Guid userId,
        MediaServerKind kind,
        IReadOnlyList<string> playlistIds,
        MediaServerStatisticsParts parts,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playlistIds);
        ArgumentNullException.ThrowIfNull(parts);
        StreamingResult<Read> read = await ReadAsync(userId, kind, playlistIds, cancellationToken);
        if (!read.IsDone)
        {
            return read.As<MediaServerStatisticsResult>();
        }

        Plan? plan = read.Value.TooLarge ? null : await PlanAsync(userId, kind, read.Value, cancellationToken);
        if (plan is null || plan.TooManyPlays)
        {
            return StreamingResult<MediaServerStatisticsResult>.Done(
                new MediaServerStatisticsResult(PlaylistFileStatus.TooLarge, null));
        }

        List<ImportedTrackValues> values = [.. plan.Values
            .Select(value => value with
            {
                Rating = parts.Ratings ? value.Rating : null,
                PlayCount = parts.PlayCounts ? value.PlayCount : null,
                LastPlayedAt = parts.PlayCounts ? value.LastPlayedAt : null,
            })
            .Where(value => value.Rating is not null || value.PlayCount is not null)];
        LibraryImportChange change = values.Count == 0
            ? new LibraryImportChange(0, 0, 0)
            : await libraryImports.ApplyAsync(userId, values, timeProvider.GetUtcNow(), cancellationToken);
        MediaServerStatistics statistics = plan.Statistics with
        {
            RatingCount = parts.Ratings ? plan.Statistics.RatingCount : 0,
            NewRatingCount = change.Ratings,
            PlayedSongCount = parts.PlayCounts ? plan.Statistics.PlayedSongCount : 0,
            PlayCount = parts.PlayCounts ? plan.Statistics.PlayCount : 0,
        };
        logger.LogInformation(
            "Statistics of a {Kind} server imported: {Ratings} ratings, {Plays} plays of {Songs} songs",
            kind,
            statistics.NewRatingCount,
            statistics.PlayCount,
            statistics.PlayedSongCount);
        return StreamingResult<MediaServerStatisticsResult>.Done(
            new MediaServerStatisticsResult(PlaylistFileStatus.Ok, statistics));
    }

    /// <summary>
    /// Reads the chosen playlists with their songs, at most as many as an import takes.
    /// </summary>
    private async Task<StreamingResult<Read>> ReadAsync(
        Guid userId,
        MediaServerKind kind,
        IReadOnlyList<string> playlistIds,
        CancellationToken cancellationToken)
    {
        PlaylistOptions limits = options.Value;
        string[] ids = [.. playlistIds.Distinct(StringComparer.Ordinal)];
        StreamingResult<MediaServerSession> opened = await access.OpenAsync(userId, kind, cancellationToken);
        if (!opened.IsDone)
        {
            return opened.As<Read>();
        }

        MediaServerSession session = opened.Value;
        if (ids.Length > limits.MaxImportPlaylists)
        {
            return StreamingResult<Read>.Done(new Read(session.Credential.ServerKey, [], true));
        }

        List<(string Id, MediaServerPlaylistSongs Songs)> playlists = [];
        int budget = limits.MaxImportSongs;
        foreach (string id in ids)
        {
            StreamingResult<MediaServerPlaylistSongs> read = await access.CheckedAsync(
                session,
                await session.Client.ReadPlaylistAsync(session.Credential, id, budget, cancellationToken),
                cancellationToken);
            if (!read.IsDone)
            {
                return read.As<Read>();
            }

            if (read.Value.TooLarge)
            {
                return StreamingResult<Read>.Done(new Read(session.Credential.ServerKey, [], true));
            }

            budget -= read.Value.Songs.Count;
            playlists.Add((id, read.Value));
        }

        return StreamingResult<Read>.Done(new Read(session.Credential.ServerKey, playlists, false));
    }

    /// <summary>
    /// The ratings and plays of the songs of the playlists for the songs of the library: each song of the server once,
    /// the best rating and the sum of the plays of the songs of the server that are one song of the library, at the
    /// time of the last play (a play without time counts now, a time in the future as now).
    /// </summary>
    private async Task<Plan> PlanAsync(
        Guid userId,
        MediaServerKind kind,
        Read read,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        List<MediaServerSong> songs = [.. read.Playlists
            .SelectMany(playlist => playlist.Songs.Songs)
            .DistinctBy(song => song.ItemId, StringComparer.Ordinal)];
        IReadOnlyList<Guid?> trackIds = await imports.FindLibraryTracksAsync(
            [.. songs.Select(SongOf)],
            cancellationToken);
        bool ratings = MediaServerKinds.OffersRatings(kind);
        bool plays = MediaServerKinds.OffersPlayCounts(kind);
        List<(Guid TrackId, int? Rating, long Plays, DateTimeOffset? LastPlayedAt)> groups = [.. songs
            .Select((song, index) => (Song: song, TrackId: trackIds[index]))
            .Where(item => item.TrackId is not null)
            .GroupBy(item => item.TrackId!.Value)
            .Select(group => (
                TrackId: group.Key,
                Rating: ratings ? group.Max(item => item.Song.Rating) : null,
                Plays: plays ? group.Sum(item => (long)(item.Song.PlayCount ?? 0)) : 0,
                LastPlayedAt: group.Max(item => item.Song.LastPlayedAt)))];
        var states = (await libraryImports.ListTrackStatesAsync(
                userId,
                [.. groups.Select(group => group.TrackId)],
                cancellationToken))
            .ToDictionary(state => state.TrackId);

        List<ImportedTrackValues> values = [];
        int ratingCount = 0;
        long added = 0;
        long total = 0;
        foreach ((Guid TrackId, int? Rating, long Plays, DateTimeOffset? LastPlayedAt) group in groups)
        {
            if (!states.TryGetValue(group.TrackId, out ImportedTrackStateRow? state))
            {
                continue;
            }

            if (group.Rating is not null)
            {
                ratingCount++;
            }

            int? rating = group.Rating is { } stars && state.Rating is null ? stars : null;
            int? playCount = group.Plays > state.ImportedPlays ? (int)Math.Min(group.Plays, int.MaxValue) : null;
            if (rating is null && playCount is null)
            {
                continue;
            }

            DateTimeOffset lastPlayed = group.LastPlayedAt is { } last && last < now ? last : now;
            values.Add(new ImportedTrackValues(
                group.TrackId,
                rating,
                playCount,
                playCount is null ? null : lastPlayed));
            if (playCount is { } count)
            {
                added += count - state.ImportedPlays;
                total += count;
            }
        }

        MediaServerStatistics statistics = new(
            ratings,
            plays,
            ratingCount,
            values.Count(value => value.Rating is not null),
            values.Count(value => value.PlayCount is not null),
            (int)Math.Min(added, int.MaxValue));
        return new Plan(statistics, values, total > options.Value.MaxLibraryImportPlays);
    }

    private static ImportedSong SongOf(MediaServerSong song)
    {
        return new ImportedSong(song.Title, song.Artists, song.Album, song.Duration, song.Path);
    }

    /// <param name="ServerKey">The key of the server in the ids of the imported playlists.</param>
    /// <param name="Playlists">The playlists in the order they were chosen.</param>
    /// <param name="TooLarge">Whether there are more playlists or songs than an import takes.</param>
    private sealed record Read(
        string ServerKey,
        IReadOnlyList<(string Id, MediaServerPlaylistSongs Songs)> Playlists,
        bool TooLarge);

    /// <param name="Statistics">What an import of statistics takes over.</param>
    /// <param name="Values">The values for the songs of the library.</param>
    /// <param name="TooManyPlays">Whether the plays are more than an import takes.</param>
    private sealed record Plan(MediaServerStatistics Statistics, List<ImportedTrackValues> Values, bool TooManyPlays);
}
