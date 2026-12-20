using WaveMP.Data.Projections;

namespace WaveMP.Core.Library.Covers;

/// <summary>
/// The ordered lists of covers that the library shows, e.g. to prepare them in advance. For an album with a picture
/// this is the list of the album, which all its tracks show as well; for an album without one these are the lists of
/// its tracks with covers of their own. Identical lists come only once. Every list follows the order of
/// <see cref="CoverResolver"/>.
/// </summary>
public static class CoverChoices
{
    /// <summary>
    /// The lists of an album from the covers of the album and of its tracks.
    /// </summary>
    /// <param name="candidatesOfAlbum">The covers of the album and of its tracks.</param>
    public static IReadOnlyList<IReadOnlyList<CoverCandidateRow>> ForAlbum(
        IEnumerable<CoverCandidateRow> candidatesOfAlbum)
    {
        CoverCandidateRow[] candidates = [.. candidatesOfAlbum];
        IReadOnlyList<CoverCandidateRow> album = CoverResolver.OrderForAlbum(candidates);
        if (album.Count > 0)
        {
            return [album];
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        return [.. candidates
            .Select(candidate => candidate.TrackId)
            .OfType<Guid>()
            .Distinct()
            .Order()
            .Select(trackId => CoverResolver.OrderOwn(trackId, candidates))
            .Where(list => list.Count > 0 && seen.Add(KeyOf(list)))];
    }

    /// <summary>
    /// The list of a track from its covers and the covers of its album.
    /// </summary>
    /// <param name="trackId">Id of the track.</param>
    /// <param name="candidates">The covers of the track and of its album.</param>
    public static IReadOnlyList<CoverCandidateRow> ForTrack(Guid trackId, IEnumerable<CoverCandidateRow> candidates)
    {
        return CoverResolver.OrderForTrack(trackId, candidates);
    }

    /// <summary>
    /// Identifies a list by the pictures it shows in their order, independent of the covers that refer to them.
    /// </summary>
    public static string KeyOf(IEnumerable<CoverCandidateRow> ordered)
    {
        return string.Join(
            ';',
            ordered.Select(candidate =>
                candidate.MediaFileId.ToString("N") + CoverSourceCodes.Of(candidate.Source)));
    }
}
