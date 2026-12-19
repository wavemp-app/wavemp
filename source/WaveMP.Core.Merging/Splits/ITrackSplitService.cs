namespace WaveMP.Core.Merging.Splits;

/// <summary>
/// Splits a song into two for the admin, the opposite of a merge: for files that belong to one song but do not match,
/// e.g. a video of a different version than the audio file. The chosen files get a new base name in the folder of the
/// song, so the next scan does not group them again; they are renamed, never copied. The plays, ratings, favorites,
/// playlist entries and lyrics stay with the song; the new song starts empty and reads its metadata from its files.
/// The two songs are remembered as "not the same song", so the duplicate suggestions do not propose to merge them.
/// </summary>
public interface ITrackSplitService
{
    /// <summary>
    /// Shows what a split would do, with the base name WaveMP proposes. Changes nothing. Without chosen files it shows
    /// the files of the song only.
    /// </summary>
    Task<TrackSplitResult> PreviewAsync(TrackSplitRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Splits the song: renames the chosen files (all or none), makes the new song and reads the folder again. Returns
    /// what it did, with the id of the new song.
    /// </summary>
    Task<TrackSplitResult> SplitAsync(TrackSplitRequest request, CancellationToken cancellationToken = default);
}
