using WaveMP.Data.Projections;

namespace WaveMP.Core.Library.Covers;

/// <summary>
/// Finds the covers of tracks and albums by the one fixed rule of the covers (see <see cref="CoverResolver"/>): an
/// album shows its picture, a track the picture of its album, otherwise its own cover. Reading the pictures is the task
/// of <see cref="ICoverSourceReader"/>.
/// </summary>
public interface ICoverService
{
    /// <summary>
    /// The covers that may be shown for a track, the best first: the picture of its album, otherwise its own cover.
    /// </summary>
    Task<CoverCandidates> GetTrackCandidatesAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The own covers of a track, the best first, also when its album has a picture that the track shows instead: its
    /// picture kept in the data folder, its picture file (<c>Song.jpg</c>) and the pictures embedded in its files.
    /// </summary>
    Task<CoverCandidates> GetTrackOwnCandidatesAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The picture of an album, the best first: its picture file or its picture kept in the data folder.
    /// </summary>
    Task<CoverCandidates> GetAlbumCandidatesAsync(Guid albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The ordered lists of covers that the library shows: per album the list of the album or, without a picture of the
    /// album, the lists of its tracks with covers of their own, then the list of every track without album. Identical
    /// lists come only once, empty lists never. Reads the library in batches. The pictures of artists are prepared by
    /// their own.
    /// </summary>
    IAsyncEnumerable<IReadOnlyList<CoverCandidateRow>> EnumerateShownCoversAsync(
        CancellationToken cancellationToken = default);
}
