namespace WaveMP.Core.Trash.Deletions;

/// <summary>
/// Deletes a song or single files of it for the admin. The files go into the trash of their media folder (never
/// deleted directly); the song leaves the library with its plays, ratings, playlist entries and favorites only when it
/// is deleted as a whole. Deleting files that leave the song without an audio and a video file deletes the whole song,
/// since a song needs one of them: <see cref="TrackDeletionPreview.DeletesSong"/> says so beforehand.
/// </summary>
public interface ITrackDeletionService
{
    /// <summary>
    /// Shows what a deletion would remove: the files with their sizes and, if the song goes, its data of the profiles.
    /// </summary>
    /// <param name="trackId">Id of the song.</param>
    /// <param name="fileIds">Files of the song to delete; <c>null</c> or empty deletes the whole song.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<TrackDeletionResult> PreviewAsync(
        Guid trackId,
        IReadOnlyCollection<Guid>? fileIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves the files into the trash, all or none, removes the song from the library if it is deleted as a whole and
    /// reads its folder again, so the library knows at once which files are left. Returns what was removed.
    /// </summary>
    /// <param name="trackId">Id of the song.</param>
    /// <param name="fileIds">Files of the song to delete; <c>null</c> or empty deletes the whole song.</param>
    /// <param name="cancellationToken">Aborts the request until the files are moved.</param>
    Task<TrackDeletionResult> DeleteAsync(
        Guid trackId,
        IReadOnlyCollection<Guid>? fileIds,
        CancellationToken cancellationToken = default);
}
