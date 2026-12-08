namespace WaveMP.Data.Repositories;

public enum WantedTrackSortField
{
    /// <summary>
    /// When the song was wanted for the first time.
    /// </summary>
    CreatedAt,

    Title,

    Artist,

    /// <summary>
    /// Number of playlists that want the song.
    /// </summary>
    Wishes,
}
