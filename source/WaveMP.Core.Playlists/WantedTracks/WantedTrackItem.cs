using WaveMP.Data.Projections;

namespace WaveMP.Core.Playlists.WantedTracks;

/// <summary>
/// A wanted song in the list of the admin.
/// </summary>
/// <param name="Track">The wanted song.</param>
/// <param name="Wishes">The playlists that want it, by profile.</param>
/// <param name="Matches">Its possible matches in the library the admin has not decided on, the most similar
/// first.</param>
public sealed record WantedTrackItem(
    WantedTrackRow Track,
    IReadOnlyList<WantedTrackWish> Wishes,
    IReadOnlyList<WantedTrackPossibleMatch> Matches)
{
    /// <summary>
    /// The wishes grouped by profile: each profile once, in the order of its first wish, with its playlists in the
    /// order of the wishes and each playlist once.
    /// </summary>
    public IReadOnlyList<WantedTrackProfile> Profiles { get; } = WantedTrackProfile.Of(Wishes);
}
