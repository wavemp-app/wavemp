namespace WaveMP.Data.Projections;

/// <summary>
/// A wanted song in the list of the admin: what it is, which profiles want it in which playlists, and its possible
/// matches in the library.
/// </summary>
/// <param name="Track">The wanted song.</param>
/// <param name="Wishes">The playlists that want it, by profile and playlist name.</param>
/// <param name="Matches">Its possible matches the admin has not decided on, the most similar first.</param>
public sealed record WantedTrackListItem(
    WantedTrackRow Track,
    IReadOnlyList<WantedTrackWish> Wishes,
    IReadOnlyList<WantedTrackMatchRow> Matches);
