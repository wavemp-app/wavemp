namespace WaveMP.Data.Projections;

/// <summary>
/// A playlist of a profile that wants a song without file.
/// </summary>
/// <param name="UserId">Id of the profile.</param>
/// <param name="UserName">Name of the profile.</param>
/// <param name="PlaylistId">Id of the playlist.</param>
/// <param name="PlaylistName">Name of the playlist.</param>
/// <param name="AddedAt">When the song was added to the playlist (first entry, if it is in it more than once).</param>
public sealed record WantedTrackWish(
    Guid UserId,
    string UserName,
    Guid PlaylistId,
    string PlaylistName,
    DateTimeOffset AddedAt);
