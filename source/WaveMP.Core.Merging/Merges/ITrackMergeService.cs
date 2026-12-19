namespace WaveMP.Core.Merging.Merges;

/// <summary>
/// Merges songs into one for the admin, e.g. an old audio file and a later video of the same song whose file names
/// differ, or duplicates of the same kind. Nothing is merged without a confirmation of the admin: the preview shows
/// what happens before. The data of the profiles (plays, ratings, favorites, playlist entries, queues) and the lyrics
/// and pictures of the songs that go move to the song that stays, by id. Files are never deleted: the files the merged
/// song does not keep go into the trash.
/// </summary>
public interface ITrackMergeService
{
    /// <summary>
    /// Shows what a merge would do. Changes nothing.
    /// </summary>
    Task<TrackMergeResult> PreviewAsync(TrackMergeRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Merges the songs: moves the files (all or none), writes the merge to the database and reads the folders of the
    /// songs again. Returns what it did.
    /// </summary>
    Task<TrackMergeResult> MergeAsync(TrackMergeRequest request, CancellationToken cancellationToken = default);
}
