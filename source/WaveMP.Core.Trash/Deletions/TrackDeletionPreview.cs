using WaveMP.Data.Repositories;

namespace WaveMP.Core.Trash.Deletions;

/// <summary>
/// What a deletion removes (or removed).
/// </summary>
/// <param name="TrackId">Id of the song.</param>
/// <param name="DeletesSong">Whether the song leaves the library: it is deleted as a whole, or the files leave it
/// without an audio and a video file. Then <paramref name="Files"/> holds all its files.</param>
/// <param name="Files">The files that go into the trash, sorted by path.</param>
/// <param name="RemainingFiles">Number of files the song keeps; 0 if it is deleted.</param>
/// <param name="Plays">Plays of the song in the history of all profiles that go with it; 0 if the song stays.</param>
/// <param name="Ratings">Ratings of all profiles that go with the song; 0 if the song stays.</param>
/// <param name="PlaylistEntries">Entries in the playlists of all profiles that go with the song; 0 if the song
/// stays.</param>
/// <param name="Favorites">Favorites of all profiles that go with the song; 0 if the song stays.</param>
public sealed record TrackDeletionPreview(
    Guid TrackId,
    bool DeletesSong,
    IReadOnlyList<TrackDeletionFile> Files,
    int RemainingFiles,
    int Plays,
    int Ratings,
    int PlaylistEntries,
    int Favorites)
{
    /// <summary>
    /// Size of all files that go into the trash, in bytes.
    /// </summary>
    public long TotalSize => Files.Sum(file => file.Size);
}
