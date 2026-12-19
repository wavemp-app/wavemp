namespace WaveMP.Data.Repositories;

/// <summary>
/// What the deletion of a song or of single files of it by the admin needs from the library: the song with its files
/// and the data of the profiles that goes with the song, and the removal of the song. Nothing is tracked.
/// </summary>
public interface ITrackDeletionRepository
{
    /// <summary>
    /// The song with all its files and the number of plays, ratings, playlist entries and favorites of all profiles;
    /// <c>null</c> if the song does not exist.
    /// </summary>
    Task<TrackDeletionTarget?> GetAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the song from the library: its plays, ratings, playlist entries, favorites and all other data of it go
    /// with it. Its files stay in the library without a song until the folder is read again, which removes the files
    /// that are gone. Returns <c>false</c> if the song does not exist.
    /// </summary>
    Task<bool> DeleteTrackAsync(Guid trackId, CancellationToken cancellationToken = default);
}
