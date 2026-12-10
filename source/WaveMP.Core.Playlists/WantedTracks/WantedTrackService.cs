using WaveMP.Core.Metadata.Matches;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Playlists.WantedTracks;

internal sealed class WantedTrackService(IWantedTrackRepository wantedTracks, TimeProvider timeProvider)
    : IWantedTrackService
{
    public async Task<Page<WantedTrackItem>> ListAsync(
        WantedTrackListQuery query,
        CancellationToken cancellationToken = default)
    {
        Page<WantedTrackListItem> page = await wantedTracks.ListAsync(query, cancellationToken);
        IReadOnlyList<WantedTrackItem> items = await WithSongsAsync(page.Items, cancellationToken);
        return new Page<WantedTrackItem>(items, page.Offset, page.Limit, page.Total);
    }

    public async Task<WantedTrackItem?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        WantedTrackListItem? item = await wantedTracks.FindAsync(id, cancellationToken);
        return item is null ? null : (await WithSongsAsync([item], cancellationToken))[0];
    }

    public async Task<WantedTrackItem?> SetDeclinedAsync(
        Guid id,
        bool declined,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        bool found = await wantedTracks.SetDeclinedAsync(
            id,
            declined ? timeProvider.GetUtcNow() : null,
            declined ? userId : null,
            cancellationToken);
        return found ? await GetAsync(id, cancellationToken) : null;
    }

    public Task<WantedTrackAttachStatus> AttachAsync(
        Guid id,
        Guid trackId,
        CancellationToken cancellationToken = default)
    {
        return wantedTracks.AttachAsync(id, trackId, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<bool> DismissMatchAsync(Guid id, Guid trackId, CancellationToken cancellationToken = default)
    {
        return wantedTracks.DismissMatchAsync(id, trackId, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<IReadOnlyDictionary<Guid, int>> CountMatchesAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        return trackIds.Count == 0
            ? Task.FromResult<IReadOnlyDictionary<Guid, int>>(new Dictionary<Guid, int>())
            : wantedTracks.CountMatchesOfTracksAsync(trackIds, cancellationToken);
    }

    /// <summary>
    /// The items with the songs of the library of their possible matches; a match whose song is gone is left out.
    /// </summary>
    private async Task<IReadOnlyList<WantedTrackItem>> WithSongsAsync(
        IReadOnlyList<WantedTrackListItem> items,
        CancellationToken cancellationToken)
    {
        Guid[] trackIds = [.. items.SelectMany(item => item.Matches).Select(match => match.TrackId).Distinct()];
        IReadOnlyList<LibrarySongRow> songs = trackIds.Length == 0
            ? []
            : await wantedTracks.ListLibrarySongsByIdsAsync(trackIds, cancellationToken);
        var byId = songs.ToDictionary(song => song.TrackId);
        return [.. items.Select(item =>
        {
            var wanted = SongKeys.Of(new SongValues(
                item.Track.Title,
                item.Track.Artist is null ? [] : [item.Track.Artist],
                item.Track.Album,
                item.Track.Duration));
            return new WantedTrackItem(
                item.Track,
                item.Wishes,
                [.. item.Matches
                    .Where(match => byId.ContainsKey(match.TrackId))
                    .Select(match => PossibleMatchOf(wanted, byId[match.TrackId], match))]);
        })];
    }

    private static WantedTrackPossibleMatch PossibleMatchOf(
        SongKeys wanted,
        LibrarySongRow song,
        WantedTrackMatchRow match)
    {
        var library = SongKeys.Of(new SongValues(song.Title, song.Artists, song.Album, song.Duration));
        return new WantedTrackPossibleMatch(
            song,
            match.Score,
            match.FoundAt,
            SongMatcher.CompareFields(wanted, library));
    }
}
