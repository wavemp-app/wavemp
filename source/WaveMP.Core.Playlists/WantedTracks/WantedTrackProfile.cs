using WaveMP.Data.Projections;

namespace WaveMP.Core.Playlists.WantedTracks;

/// <summary>
/// A profile that wants a song, with its playlists that want it.
/// </summary>
/// <param name="UserId">Id of the profile.</param>
/// <param name="UserName">Name of the profile.</param>
/// <param name="Playlists">Its playlists that want the song, each once.</param>
public sealed record WantedTrackProfile(
    Guid UserId,
    string UserName,
    IReadOnlyList<WantedTrackProfilePlaylist> Playlists)
{
    /// <summary>
    /// The wishes grouped by profile: each profile once, in the order of its first wish, with its playlists in the
    /// order of the wishes and each playlist once.
    /// </summary>
    public static IReadOnlyList<WantedTrackProfile> Of(IEnumerable<WantedTrackWish> wishes)
    {
        ArgumentNullException.ThrowIfNull(wishes);
        return [.. wishes
            .GroupBy(wish => wish.UserId)
            .Select(group => new WantedTrackProfile(
                group.Key,
                group.First().UserName,
                [.. group
                    .DistinctBy(wish => wish.PlaylistId)
                    .Select(wish => new WantedTrackProfilePlaylist(wish.PlaylistId, wish.PlaylistName))]))];
    }
}
