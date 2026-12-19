namespace WaveMP.Service.Dtos;

/// <summary>
/// What deleting a track or files of it removes (preview) or removed. The files go into the trash of their media
/// folder, where the admin can restore them until their days are up. The track itself (with its plays, ratings,
/// playlist entries and favorites) leaves the library only when it is deleted as a whole, or when the files leave it
/// without an audio and a video file; then all its files go with it.
/// </summary>
public sealed class TrackDeletionDto
{
    /// <summary>
    /// Id of the track.
    /// </summary>
    public required Guid TrackId { get; init; }

    /// <summary>
    /// Whether the track leaves the library. Then the files are all files of the track and the counts below say which
    /// data of the profiles goes with it.
    /// </summary>
    public required bool DeletesSong { get; init; }

    /// <summary>
    /// The files that go into the trash, sorted by path.
    /// </summary>
    public required IReadOnlyList<TrackDeletionFileDto> Files { get; init; }

    /// <summary>
    /// Size of all files that go into the trash in bytes.
    /// </summary>
    public required long TotalSizeBytes { get; init; }

    /// <summary>
    /// Number of files the track keeps; 0 if it leaves the library.
    /// </summary>
    public required int RemainingFileCount { get; init; }

    /// <summary>
    /// Plays of the track in the history of all profiles that go with it; 0 if the track stays.
    /// </summary>
    public required int PlayCount { get; init; }

    /// <summary>
    /// Ratings of all profiles that go with the track; 0 if the track stays.
    /// </summary>
    public required int RatingCount { get; init; }

    /// <summary>
    /// Entries of the track in the playlists of all profiles that go with it; 0 if the track stays.
    /// </summary>
    public required int PlaylistEntryCount { get; init; }

    /// <summary>
    /// Favorites of all profiles that go with the track; 0 if the track stays.
    /// </summary>
    public required int FavoriteCount { get; init; }
}
