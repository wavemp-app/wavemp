using System.Runtime.CompilerServices;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Library.Covers;

internal sealed class CoverService(ICoverRepository covers) : ICoverService
{
    internal const int AlbumBatchSize = 200;
    internal const int TrackBatchSize = 500;

    public async Task<CoverCandidates> GetTrackCandidatesAsync(
        Guid trackId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CoverCandidateRow>? candidates = await covers.GetTrackCandidatesAsync(trackId, cancellationToken);
        return candidates is null
            ? CoverCandidates.OwnerNotFound
            : new CoverCandidates(true, CoverResolver.OrderForTrack(trackId, candidates));
    }

    public async Task<CoverCandidates> GetTrackOwnCandidatesAsync(
        Guid trackId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CoverCandidateRow>? candidates = await covers.GetTrackCandidatesAsync(trackId, cancellationToken);
        return candidates is null
            ? CoverCandidates.OwnerNotFound
            : new CoverCandidates(true, CoverResolver.OrderOwn(trackId, candidates));
    }

    public async Task<CoverCandidates> GetAlbumCandidatesAsync(
        Guid albumId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CoverCandidateRow>? candidates = await covers.GetAlbumCandidatesAsync(albumId, cancellationToken);
        return candidates is null
            ? CoverCandidates.OwnerNotFound
            : new CoverCandidates(true, CoverResolver.OrderForAlbum(candidates));
    }

    public async IAsyncEnumerable<IReadOnlyList<CoverCandidateRow>> EnumerateShownCoversAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);

        IReadOnlyList<Guid> albumIds = await covers.ListAlbumIdsWithCoversAsync(cancellationToken);
        foreach (Guid[] batch in albumIds.Chunk(AlbumBatchSize))
        {
            IReadOnlyList<CoverCandidateRow> candidates =
                await covers.GetAlbumBatchCandidatesAsync(batch, cancellationToken);
            foreach (IGrouping<Guid?, CoverCandidateRow> album in candidates
                .GroupBy(candidate => candidate.AlbumId ?? candidate.TrackAlbumId)
                .OrderBy(album => album.Key))
            {
                foreach (IReadOnlyList<CoverCandidateRow> list in CoverChoices.ForAlbum(album))
                {
                    if (seen.Add(CoverChoices.KeyOf(list)))
                    {
                        yield return list;
                    }
                }
            }
        }

        IReadOnlyList<Guid> trackIds = await covers.ListLooseTrackIdsWithCoversAsync(cancellationToken);
        foreach (Guid[] batch in trackIds.Chunk(TrackBatchSize))
        {
            IReadOnlyList<CoverCandidateRow> candidates =
                await covers.GetTrackBatchCandidatesAsync(batch, cancellationToken);
            foreach (IGrouping<Guid?, CoverCandidateRow> track in candidates
                .GroupBy(candidate => candidate.TrackId)
                .OrderBy(track => track.Key))
            {
                IReadOnlyList<CoverCandidateRow> list = CoverChoices.ForTrack(track.Key ?? Guid.Empty, track);
                if (list.Count > 0 && seen.Add(CoverChoices.KeyOf(list)))
                {
                    yield return list;
                }
            }
        }
    }
}
