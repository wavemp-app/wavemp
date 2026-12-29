using WaveMP.Core.Analysis.Services;
using WaveMP.Core.OnlineMetadata.Genres;
using WaveMP.Core.Playlists.WantedTracks;
using WaveMP.Data.Projections;
using WaveMP.Service.Dtos;
using WaveMP.Service.Mappings;

namespace WaveMP.Service.Extensions;

public static class TrackReviewRowExtensions
{
    /// <summary>
    /// The tracks as the review inbox shows them: with the notice of their song analysis, the number of wanted songs
    /// they may be and their open proposal of a genre.
    /// </summary>
    public static async Task<IReadOnlyList<TrackReviewDto>> ToReviewDtosAsync(
        this IReadOnlyList<TrackReviewRow> rows,
        ISongSegmentService segments,
        IWantedTrackService wantedTracks,
        IGenreProposalService proposals,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. rows.Select(row => row.TrackId)];
        IReadOnlyDictionary<Guid, SongSegmentNotice> notices = await segments.FindNoticesAsync(ids, cancellationToken);
        IReadOnlyDictionary<Guid, int> matches = await wantedTracks.CountMatchesAsync(ids, cancellationToken);
        IReadOnlyDictionary<Guid, GenreProposalRow> open = await proposals.FindAsync(ids, cancellationToken);
        return
        [
            .. rows.Select(row => row.ToDto(
                notices.TryGetValue(row.TrackId, out SongSegmentNotice notice) ? notice : null,
                matches.GetValueOrDefault(row.TrackId),
                open.GetValueOrDefault(row.TrackId))),
        ];
    }
}
