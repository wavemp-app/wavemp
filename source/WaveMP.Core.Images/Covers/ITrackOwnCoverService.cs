namespace WaveMP.Core.Images.Covers;

/// <summary>
/// The own cover of a song, for the editor of the song: what it shows, and keeping an embedded picture as the picture
/// file of the song.
/// </summary>
public interface ITrackOwnCoverService
{
    /// <summary>
    /// The cover of the song; <c>null</c> if the song does not exist.
    /// </summary>
    Task<TrackCoverState?> GetStateAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes the picture embedded in the file of the song as its picture file (<c>Song.jpg</c>, decoded and written
    /// anew as JPEG like every picture an admin sets), so the song keeps it as its one picture. The embedded picture
    /// stays in the file. <see cref="LibraryCoverSaveStatus.NoEmbeddedCover"/> if the own cover of the song is no
    /// embedded picture.
    /// </summary>
    Task<LibraryCoverSaveResult> KeepEmbeddedAsync(Guid trackId, CancellationToken cancellationToken = default);
}
