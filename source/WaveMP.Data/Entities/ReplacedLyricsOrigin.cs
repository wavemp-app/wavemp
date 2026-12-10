namespace WaveMP.Data.Entities;

/// <summary>
/// Where replaced lyrics were kept before an admin replaced them. Stored as its name.
/// </summary>
public enum ReplacedLyricsOrigin
{
    /// <summary>
    /// The lyrics file of the song in the media folder (<c>Song.lrc</c>).
    /// </summary>
    File,

    /// <summary>
    /// The database, because the folder of the song could not be written when the lyrics were saved (see
    /// <see cref="LyricsDownload.Content"/>).
    /// </summary>
    Database,
}
