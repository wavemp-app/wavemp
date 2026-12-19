using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Trash.Deletions;

/// <summary>
/// Decides which files a deletion removes and whether the song goes with them.
/// </summary>
internal static class TrackDeletionPlans
{
    /// <summary>
    /// The preview of deleting the files of <paramref name="fileIds"/> (all of them for <c>null</c> or none), or
    /// <c>null</c> if one of them is no file of the song. A song keeps its data only while an audio or a video file is
    /// left; otherwise all its files go and the song with them.
    /// </summary>
    public static TrackDeletionPreview? Plan(TrackDeletionTarget target, IReadOnlyCollection<Guid>? fileIds)
    {
        HashSet<Guid> selected = fileIds is { Count: > 0 } ? [.. fileIds] : [.. target.Files.Select(file => file.Id)];
        if (!selected.IsSubsetOf(target.Files.Select(file => file.Id)))
        {
            return null;
        }

        TrackDeletionFile[] remaining = [.. target.Files.Where(file => !selected.Contains(file.Id))];
        bool deletesSong = !remaining.Any(file => file.Kind is MediaFileKind.Audio or MediaFileKind.Video);
        if (deletesSong)
        {
            return new TrackDeletionPreview(
                target.TrackId,
                DeletesSong: true,
                target.Files,
                RemainingFiles: 0,
                target.Plays,
                target.Ratings,
                target.PlaylistEntries,
                target.Favorites);
        }

        return new TrackDeletionPreview(
            target.TrackId,
            DeletesSong: false,
            [.. target.Files.Where(file => selected.Contains(file.Id))],
            remaining.Length,
            Plays: 0,
            Ratings: 0,
            PlaylistEntries: 0,
            Favorites: 0);
    }
}
