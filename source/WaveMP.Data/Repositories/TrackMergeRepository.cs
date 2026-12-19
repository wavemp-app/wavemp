using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The data of the profiles moves by id. Where a profile has an entry for the song that stays and for a song that goes
/// and only one is allowed (a rating, a favorite or thumbs down, the lyrics found online, an own album), the entry of
/// the song that stays wins.
/// </summary>
internal sealed class TrackMergeRepository(WaveMpDbContext dbContext) : ITrackMergeRepository
{
    public async Task<IReadOnlyList<TrackMergeSong>> GetSongsAsync(
        IReadOnlyList<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. trackIds.Distinct()];
        var tracks = await dbContext.Tracks.AsNoTracking()
            .Where(track => ids.Contains(track.Id))
            .Select(track => new
            {
                track.Id,
                track.SourceId,
                track.DirectoryPath,
                track.BaseName,
                track.Title,
                ArtistName = track.Artist != null ? track.Artist.Name : null,
                track.Duration,
                Plays = dbContext.PlayHistory.Count(play => play.TrackId == track.Id),
                Ratings = dbContext.TrackRatings.Count(rating => rating.TrackId == track.Id),
                PlaylistEntries = dbContext.PlaylistEntries.Count(entry => entry.TrackId == track.Id),
                Favorites = dbContext.Favorites.Count(favorite => favorite.TrackId == track.Id),
            })
            .ToListAsync(cancellationToken);
        ILookup<Guid, TrackMergeFile> files = (await dbContext.MediaFiles.AsNoTracking()
                .Where(file => file.TrackId != null && ids.Contains(file.TrackId.Value))
                .OrderBy(file => file.RelativePath)
                .Select(file => new TrackMergeFile(
                    file.Id,
                    file.TrackId!.Value,
                    file.RelativePath,
                    file.Extension,
                    file.Kind,
                    file.Size,
                    file.Bitrate,
                    file.Duration,
                    file.Width,
                    file.Height,
                    (file.Tags.Title != null ? 1 : 0)
                        + (file.Tags.Artist != null ? 1 : 0)
                        + (file.Tags.Album != null ? 1 : 0)
                        + (file.Tags.Year != null ? 1 : 0)
                        + (file.Tags.TrackNumber != null ? 1 : 0)
                        + (file.Tags.Genre != null ? 1 : 0)))
                .ToListAsync(cancellationToken))
            .ToLookup(file => file.TrackId);
        var byId = tracks.ToDictionary(track => track.Id);
        return [.. ids
            .Where(byId.ContainsKey)
            .Select(id => byId[id])
            .Select(track => new TrackMergeSong(
                track.Id,
                track.SourceId,
                track.DirectoryPath,
                track.BaseName,
                track.Title,
                track.ArtistName,
                track.Duration,
                [.. files[track.Id]],
                track.Plays,
                track.Ratings,
                track.PlaylistEntries,
                track.Favorites))];
    }

    public async Task<bool> IsBaseNameTakenAsync(
        Guid sourceId,
        string directoryPath,
        string baseName,
        CancellationToken cancellationToken = default)
    {
        string normalized = baseName.ToUpperInvariant();
        return await dbContext.MediaFiles.AnyAsync(
                file => file.SourceId == sourceId
                    && file.DirectoryPath == directoryPath
                    && file.NormalizedBaseName == normalized,
                cancellationToken)
            || await dbContext.Tracks.AnyAsync(
                track => track.SourceId == sourceId
                    && track.DirectoryPath == directoryPath
                    && track.NormalizedBaseName == normalized,
                cancellationToken);
    }

    public Task MergeAsync(TrackMergeChanges changes, CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                dbContext.ChangeTracker.Clear();
                await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(token);
                await MergeInTransactionAsync(changes, token);
                await transaction.CommitAsync(token);
                dbContext.ChangeTracker.Clear();
            },
            cancellationToken);
    }

    public Task SplitAsync(TrackSplitChanges changes, CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                dbContext.ChangeTracker.Clear();
                await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(token);
                await SplitInTransactionAsync(changes, token);
                await transaction.CommitAsync(token);
                dbContext.ChangeTracker.Clear();
            },
            cancellationToken);
    }

    private async Task MergeInTransactionAsync(TrackMergeChanges changes, CancellationToken cancellationToken)
    {
        Guid target = changes.TrackId;
        Guid[] merged = [.. changes.MergedTrackIds.Where(id => id != target).Distinct()];
        Guid[] trashed = [.. changes.TrashedFileIds];

        // The files in the trash leave the library; their covers go with them.
        await dbContext.MediaFiles.Where(file => trashed.Contains(file.Id)).ExecuteDeleteAsync(cancellationToken);
        foreach (TrackFileRename rename in changes.Renames)
        {
            await RenameAsync(rename, target, cancellationToken);
        }

        // The song plays the files the merge kept: earlier choices of the admin no longer apply.
        await dbContext.TrackFileSelections
            .Where(selection => selection.TrackId == target)
            .ExecuteDeleteAsync(cancellationToken);
        await TakeOverTrackValuesAsync(changes, merged, cancellationToken);
        foreach (Guid source in merged)
        {
            await MoveReferencesAsync(source, target, cancellationToken);
        }

        await TrackDuplicateRepository.RemoveDuplicateIssuesAsync(dbContext, [target, .. merged], cancellationToken);
        if (changes.ReplacedFiles.Count > 0)
        {
            await ReplacedFilesFollower.FollowAsync(dbContext, changes.ReplacedFiles, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        // The database removes what is left of the songs that go (their credits, covers and problems) with them.
        await dbContext.Tracks.Where(track => merged.Contains(track.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// The song that stays is known since the earliest of the songs, keeps its cover rule or takes the first one of
    /// the others, and takes the corrected song start and end of the song whose audio file or video it plays now.
    /// </summary>
    private async Task TakeOverTrackValuesAsync(
        TrackMergeChanges changes,
        Guid[] merged,
        CancellationToken cancellationToken)
    {
        Guid[] all = [changes.TrackId, .. merged];
        List<Track> tracks = await dbContext.Tracks.AsTracking()
            .Where(track => all.Contains(track.Id))
            .ToListAsync(cancellationToken);
        Track target = tracks.Single(track => track.Id == changes.TrackId);
        target.FirstSeenAt = tracks.Min(track => track.FirstSeenAt);
        target.CoverPriority ??= merged
            .Select(id => tracks.FirstOrDefault(track => track.Id == id)?.CoverPriority)
            .FirstOrDefault(priority => priority is not null);
        if (changes.AudioTrackId is { } audioTrackId && audioTrackId != target.Id
            && tracks.FirstOrDefault(track => track.Id == audioTrackId) is { } audio)
        {
            target.AudioSongStartMilliseconds = audio.AudioSongStartMilliseconds;
            target.AudioSongEndMilliseconds = audio.AudioSongEndMilliseconds;
        }

        if (changes.VideoTrackId is { } videoTrackId && videoTrackId != target.Id
            && tracks.FirstOrDefault(track => track.Id == videoTrackId) is { } video)
        {
            target.VideoSongStartMilliseconds = video.VideoSongStartMilliseconds;
            target.VideoSongEndMilliseconds = video.VideoSongEndMilliseconds;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
    }

    private async Task RenameAsync(TrackFileRename rename, Guid? trackId, CancellationToken cancellationToken)
    {
        string path = rename.RelativePath;
        int slash = path.LastIndexOf('/');
        string directory = slash < 0 ? string.Empty : path[..slash];
        string fileName = path[(slash + 1)..];
        int dot = fileName.LastIndexOf('.');
        string baseName = dot <= 0 ? fileName : fileName[..dot];
        string normalizedBaseName = baseName.ToUpperInvariant();
        await dbContext.MediaFiles
            .Where(file => file.Id == rename.MediaFileId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(file => file.RelativePath, path)
                    .SetProperty(file => file.DirectoryPath, directory)
                    .SetProperty(file => file.FileName, fileName)
                    .SetProperty(file => file.BaseName, baseName)
                    .SetProperty(file => file.NormalizedBaseName, normalizedBaseName)
                    .SetProperty(file => file.TrackId, trackId)
                    .SetProperty(file => file.IsPrimary, false),
                cancellationToken);
    }

    /// <summary>
    /// Moves everything that refers to a song that goes to the song that stays.
    /// </summary>
    private async Task MoveReferencesAsync(Guid source, Guid target, CancellationToken cancellationToken)
    {
        await dbContext.PlayHistory
            .Where(play => play.TrackId == source)
            .ExecuteUpdateAsync(setters => setters.SetProperty(play => play.TrackId, target), cancellationToken);
        await dbContext.PlaylistEntries
            .Where(entry => entry.TrackId == source)
            .ExecuteUpdateAsync(setters => setters.SetProperty(entry => entry.TrackId, target), cancellationToken);
        await dbContext.TrackSkips
            .Where(skip => skip.TrackId == source)
            .ExecuteUpdateAsync(setters => setters.SetProperty(skip => skip.TrackId, target), cancellationToken);
        await dbContext.TrackRatings
            .Where(rating => rating.TrackId == source
                && !dbContext.TrackRatings.Any(other => other.TrackId == target && other.UserId == rating.UserId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(rating => rating.TrackId, target), cancellationToken);

        // A profile has a song either as favorite or with thumbs down, never both.
        await dbContext.Favorites
            .Where(favorite => favorite.TrackId == source
                && !dbContext.Favorites.Any(other => other.TrackId == target && other.UserId == favorite.UserId)
                && !dbContext.TrackDislikes.Any(other => other.TrackId == target && other.UserId == favorite.UserId))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(favorite => favorite.TrackId, target),
                cancellationToken);
        await dbContext.TrackDislikes
            .Where(dislike => dislike.TrackId == source
                && !dbContext.TrackDislikes.Any(other => other.TrackId == target && other.UserId == dislike.UserId)
                && !dbContext.Favorites.Any(other => other.TrackId == target && other.UserId == dislike.UserId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(dislike => dislike.TrackId, target), cancellationToken);
        await dbContext.WantedTrackMatches
            .Where(match => match.TrackId == source
                && !dbContext.WantedTrackMatches.Any(other =>
                    other.TrackId == target && other.WantedTrackId == match.WantedTrackId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(match => match.TrackId, target), cancellationToken);
        await MoveOwnAlbumsAsync(source, target, cancellationToken);

        if (!await dbContext.LyricsDownloads.AnyAsync(download => download.TrackId == target, cancellationToken))
        {
            await dbContext.LyricsDownloads
                .Where(download => download.TrackId == source)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(download => download.TrackId, target),
                    cancellationToken);
        }

        if (!await dbContext.OnlineCovers.AnyAsync(cover => cover.TrackId == target, cancellationToken))
        {
            await dbContext.OnlineCovers
                .Where(cover => cover.TrackId == source)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(cover => cover.TrackId, (Guid?)target),
                    cancellationToken);
        }

        await dbContext.ImportItems
            .Where(item => item.TrackId == source)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.TrackId, (Guid?)target), cancellationToken);
        await dbContext.ImportItems
            .Where(item => item.DuplicateTrackId == source)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.DuplicateTrackId, (Guid?)target),
                cancellationToken);

        // An import whose file is part of the merged song is no duplicate of it.
        await dbContext.ImportItems
            .Where(item => item.TrackId == target && item.DuplicateTrackId == target)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.DuplicateTrackId, (Guid?)null),
                cancellationToken);
        await MoveDistinctionsAsync(source, target, cancellationToken);
        await MovePlaybackStatesAsync(source, target, cancellationToken);
    }

    /// <summary>
    /// A song belongs to at most one own album: the song that stays takes the place of the song that goes in an own
    /// album it is not part of yet, unless it is a member of another one already.
    /// </summary>
    private async Task MoveOwnAlbumsAsync(Guid source, Guid target, CancellationToken cancellationToken)
    {
        List<OwnAlbumTrack> rows = await dbContext.OwnAlbumTracks.AsNoTracking()
            .Where(row => row.TrackId == source)
            .ToListAsync(cancellationToken);
        foreach (OwnAlbumTrack row in rows)
        {
            bool inAlbum = await dbContext.OwnAlbumTracks.AnyAsync(
                other => other.TrackId == target && other.OwnAlbumId == row.OwnAlbumId,
                cancellationToken);
            bool member = row.State == OwnAlbumTrackState.Member && await dbContext.OwnAlbumTracks.AnyAsync(
                other => other.TrackId == target && other.State == OwnAlbumTrackState.Member,
                cancellationToken);
            if (inAlbum || member)
            {
                continue;
            }

            await dbContext.OwnAlbumTracks
                .Where(other => other.TrackId == source && other.OwnAlbumId == row.OwnAlbumId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(other => other.TrackId, target), cancellationToken);
        }
    }

    /// <summary>
    /// The songs marked as "not the same song" as the song that goes are marked so with the song that stays.
    /// </summary>
    private async Task MoveDistinctionsAsync(Guid source, Guid target, CancellationToken cancellationToken)
    {
        List<TrackDistinction> pairs = await dbContext.TrackDistinctions.AsNoTracking()
            .Where(pair => pair.FirstTrackId == source || pair.SecondTrackId == source)
            .ToListAsync(cancellationToken);
        foreach (TrackDistinction pair in pairs)
        {
            Guid other = pair.FirstTrackId == source ? pair.SecondTrackId : pair.FirstTrackId;
            if (other == target)
            {
                continue;
            }

            (Guid first, Guid second) = TrackDistinction.Order(target, other);
            string origin = pair.Origin.ToString();
            await dbContext.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO track_distinctions (first_track_id, second_track_id, origin, created_at)
                VALUES ({first}, {second}, {origin}, {pair.CreatedAt})
                ON CONFLICT DO NOTHING
                """,
                cancellationToken);
        }
    }

    /// <summary>
    /// The saved queues and track radios of the profiles play the song that stays instead.
    /// </summary>
    private async Task MovePlaybackStatesAsync(Guid source, Guid target, CancellationToken cancellationToken)
    {
        List<PlaybackState> states = await dbContext.PlaybackStates.AsTracking()
            .Where(state => state.TrackIds.Contains(source)
                || (state.RadioKind == PlaybackRadioKind.Track && state.RadioSeedId == source))
            .ToListAsync(cancellationToken);
        foreach (PlaybackState state in states)
        {
            state.TrackIds = [.. state.TrackIds.Select(id => id == source ? target : id)];
            if (state.RadioKind == PlaybackRadioKind.Track && state.RadioSeedId == source)
            {
                state.RadioSeedId = target;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
    }

    private async Task SplitInTransactionAsync(TrackSplitChanges changes, CancellationToken cancellationToken)
    {
        Track track = await dbContext.Tracks.AsNoTracking()
            .FirstAsync(entry => entry.Id == changes.TrackId, cancellationToken);
        Guid[] fileIds = [.. changes.Renames.Select(rename => rename.MediaFileId)];
        List<MediaFileKind> kinds = await dbContext.MediaFiles.AsNoTracking()
            .Where(file => fileIds.Contains(file.Id))
            .Select(file => file.Kind)
            .ToListAsync(cancellationToken);

        // The scan that reads the folder right after this gives the new song its metadata from its files.
        dbContext.Tracks.Add(new Track
        {
            Id = changes.NewTrackId,
            SourceId = track.SourceId,
            DirectoryPath = track.DirectoryPath,
            BaseName = changes.BaseName,
            NormalizedBaseName = changes.BaseName.ToUpperInvariant(),
            Title = changes.BaseName,
            HasAudio = kinds.Contains(MediaFileKind.Audio),
            HasVideo = kinds.Contains(MediaFileKind.Video),
            MetadataSource = TrackMetadataSource.FileName,
            FirstSeenAt = changes.CreatedAt,
            UpdatedAt = changes.CreatedAt,
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();

        foreach (TrackFileRename rename in changes.Renames)
        {
            await RenameAsync(rename, changes.NewTrackId, cancellationToken);
        }

        // Choices of the admin and covers of files that left the song no longer apply to it.
        await dbContext.TrackFileSelections
            .Where(selection => selection.TrackId == changes.TrackId && fileIds.Contains(selection.MediaFileId))
            .ExecuteDeleteAsync(cancellationToken);
        await dbContext.Covers
            .Where(cover => cover.TrackId == changes.TrackId && fileIds.Contains(cover.MediaFileId))
            .ExecuteDeleteAsync(cancellationToken);
        (Guid first, Guid second) = TrackDistinction.Order(changes.TrackId, changes.NewTrackId);
        dbContext.TrackDistinctions.Add(new TrackDistinction
        {
            FirstTrackId = first,
            SecondTrackId = second,
            Origin = TrackDistinctionOrigin.Split,
            CreatedAt = changes.CreatedAt,
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
    }
}
