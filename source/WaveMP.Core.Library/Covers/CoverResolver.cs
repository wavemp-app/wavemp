using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Library.Covers;

/// <summary>
/// Orders the covers that may be shown for a track or an album, the best first, by the one fixed rule of the covers;
/// there are no settings and no further fallbacks.
/// <list type="bullet">
/// <item>An <b>album</b> shows its picture: its picture file (<c>cover.jpg</c> or <c>Title.album.jpg</c>) or its
/// picture kept in the data folder because the media folder could not take it. Without one the clients show their
/// placeholder; an album never shows a picture embedded in its songs, the picture of a song, of another album or of an
/// artist.</item>
/// <item>A <b>track</b> shows the picture of its album. If the album has none (or the track has no album), it shows its
/// own cover: its picture kept in the data folder, its picture file with its base name (<c>Song.jpg</c>), otherwise a
/// picture embedded in its files. Without one the clients show their placeholder; a track never shows the cover of
/// another track or the picture of an artist.</item>
/// </list>
/// Within one owner a picture kept in the data folder comes first (WaveMP keeps a picture there only when the admin set
/// it and the media folder could not take it), then the primary picture, picture files before embedded pictures.
/// </summary>
public static class CoverResolver
{
    /// <summary>
    /// The covers a track shows: the covers of its album if there are any, otherwise its own covers.
    /// </summary>
    /// <param name="trackId">Id of the track.</param>
    /// <param name="candidates">The covers of the track and of its album (see
    /// <see cref="Data.Repositories.ICoverRepository.GetTrackCandidatesAsync"/>); covers of other tracks are left out.
    /// </param>
    public static IReadOnlyList<CoverCandidateRow> OrderForTrack(
        Guid trackId,
        IEnumerable<CoverCandidateRow> candidates)
    {
        CoverCandidateRow[] rows = [.. candidates];
        IReadOnlyList<CoverCandidateRow> album = OrderForAlbum(rows);
        return album.Count > 0 ? album : OrderOwn(trackId, rows);
    }

    /// <summary>
    /// The covers of an album itself, the best first; covers of its tracks are left out.
    /// </summary>
    public static IReadOnlyList<CoverCandidateRow> OrderForAlbum(IEnumerable<CoverCandidateRow> candidates)
    {
        return Order(candidates.Where(IsAlbumCover));
    }

    /// <summary>
    /// The own covers of a track, the best first, whether or not its album has a picture: its picture kept in the data
    /// folder, its picture files and the pictures embedded in its files.
    /// </summary>
    public static IReadOnlyList<CoverCandidateRow> OrderOwn(Guid trackId, IEnumerable<CoverCandidateRow> candidates)
    {
        return Order(candidates.Where(candidate => candidate.TrackId == trackId));
    }

    /// <summary>
    /// Whether a cover is the picture of an album: its picture file or its picture kept in the data folder.
    /// </summary>
    public static bool IsAlbumCover(CoverCandidateRow candidate)
    {
        return candidate.AlbumId is not null;
    }

    private static CoverCandidateRow[] Order(IEnumerable<CoverCandidateRow> candidates)
    {
        return [.. candidates
            .OrderBy(candidate => candidate.Source switch
            {
                CoverSource.Online => 0,
                CoverSource.File => 1,
                _ => 2,
            })
            .ThenByDescending(candidate => candidate.IsPrimary)
            .ThenBy(candidate => candidate.CoverId)];
    }
}
