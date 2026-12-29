using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

internal sealed class GenreLookupRepository(WaveMpDbContext dbContext) : IGenreLookupRepository
{
    public async Task<IReadOnlyList<GenreLookupTrackRow>> ListTracksToLookUpAsync(
        int limit,
        IReadOnlyCollection<Guid> excluded,
        DateTimeOffset lookUpAgainBefore,
        CancellationToken cancellationToken = default)
    {
        Guid[] skipped = [.. excluded];
        var rows = await dbContext.Tracks.AsNoTracking()
            .Where(track => track.GenreId == null
                && track.Files.Any(file => file.IsPrimary && file.Kind == MediaFileKind.Audio))
            .Where(track => !dbContext.GenreLookups.Any(lookup => lookup.TrackId == track.Id)
                || dbContext.GenreLookups.Any(lookup => lookup.TrackId == track.Id
                    && (lookup.Status == GenreLookupStatus.NotFound || lookup.Status == GenreLookupStatus.Applied)
                    && lookup.LookedUpAt < lookUpAgainBefore))
            .Where(track => !skipped.Contains(track.Id))
            .OrderBy(track => dbContext.GenreLookups.Any(lookup => lookup.TrackId == track.Id))
            .ThenBy(track => track.FirstSeenAt)
            .ThenBy(track => track.Id)
            .Select(track => new
            {
                track.Id,
                track.Title,
                ArtistName = track.Artist != null ? track.Artist.Name : null,
                AlbumTitle = track.Album != null ? track.Album.Title : null,
                track.Duration,
                ArtistMusicBrainzId = track.Artist != null ? track.Artist.MusicBrainzArtistId : null,
                Audio = track.Files
                    .Where(file => file.IsPrimary && file.Kind == MediaFileKind.Audio)
                    .Select(file => new { file.SourceId, file.RelativePath, file.Tags.MusicBrainzTrackId })
                    .FirstOrDefault(),
            })
            .Take(limit)
            .ToListAsync(cancellationToken);
        return
        [
            .. rows
                .Where(row => row.Audio is not null)
                .Select(row => new GenreLookupTrackRow(
                    row.Id,
                    row.Title,
                    row.ArtistName,
                    row.AlbumTitle,
                    row.Duration,
                    row.Audio!.MusicBrainzTrackId,
                    row.ArtistMusicBrainzId,
                    row.Audio.SourceId,
                    row.Audio.RelativePath)),
        ];
    }

    public async Task<bool> SaveAsync(GenreLookup lookup, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.Tracks.AnyAsync(track => track.Id == lookup.TrackId, cancellationToken))
        {
            return false;
        }

        GenreLookup? existing = await dbContext.GenreLookups
            .FirstOrDefaultAsync(item => item.TrackId == lookup.TrackId, cancellationToken);
        if (existing is null)
        {
            existing = new GenreLookup
            {
                TrackId = lookup.TrackId,
                Status = lookup.Status,
                LookedUpAt = lookup.LookedUpAt,
            };
            dbContext.GenreLookups.Add(existing);
        }

        existing.Status = lookup.Status;
        existing.Genre = lookup.Genre;
        existing.Source = lookup.Source;
        existing.Identification = lookup.Identification;
        existing.RecordingId = lookup.RecordingId;
        existing.LookedUpAt = lookup.LookedUpAt;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // A scan may have removed the track in the meantime.
            if (await dbContext.Tracks.AnyAsync(track => track.Id == lookup.TrackId, CancellationToken.None))
            {
                throw;
            }

            dbContext.Entry(existing).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<IReadOnlyDictionary<Guid, GenreProposalRow>> FindProposalsAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        if (trackIds.Count == 0)
        {
            return new Dictionary<Guid, GenreProposalRow>();
        }

        Guid[] ids = [.. trackIds.Distinct()];
        List<GenreProposalRow> rows = await dbContext.GenreLookups.AsNoTracking()
            .Where(lookup => ids.Contains(lookup.TrackId)
                && lookup.Status == GenreLookupStatus.Proposed
                && lookup.Genre != null
                && lookup.Source != null
                && lookup.Track!.GenreId == null)
            .Select(lookup => new GenreProposalRow(
                lookup.TrackId,
                lookup.Genre!,
                lookup.Source!.Value,
                lookup.Identification,
                lookup.LookedUpAt))
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.TrackId);
    }

    public Task<int> SetProposalStatusAsync(
        IReadOnlyCollection<Guid> trackIds,
        GenreLookupStatus status,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. trackIds.Distinct()];
        return dbContext.GenreLookups
            .Where(lookup => ids.Contains(lookup.TrackId) && lookup.Status == GenreLookupStatus.Proposed)
            .ExecuteUpdateAsync(setters => setters.SetProperty(lookup => lookup.Status, status), cancellationToken);
    }

    public Task<string?> FindGenreNameAsync(string normalizedName, CancellationToken cancellationToken = default)
    {
        return dbContext.Genres.AsNoTracking()
            .Where(genre => genre.NormalizedName == normalizedName)
            .Select(genre => genre.Name)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>?> FindCachedAsync(
        string key,
        DateTimeOffset notBefore,
        CancellationToken cancellationToken = default)
    {
        OnlineGenreCacheEntry? entry = await dbContext.OnlineGenreCache.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Key == key && item.FetchedAt >= notBefore, cancellationToken);
        return entry?.Names;
    }

    public async Task SaveCachedAsync(
        string key,
        IReadOnlyList<string> names,
        DateTimeOffset fetchedAt,
        CancellationToken cancellationToken = default)
    {
        List<string> values = [.. names];
        int updated = await dbContext.OnlineGenreCache
            .Where(item => item.Key == key)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.Names, values)
                    .SetProperty(item => item.FetchedAt, fetchedAt),
                cancellationToken);
        if (updated > 0)
        {
            return;
        }

        OnlineGenreCacheEntry entry = new() { Key = key, Names = values, FetchedAt = fetchedAt };
        dbContext.OnlineGenreCache.Add(entry);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another lookup kept the same answer at the same time; one of them is enough.
            dbContext.Entry(entry).State = EntityState.Detached;
        }
    }
}
