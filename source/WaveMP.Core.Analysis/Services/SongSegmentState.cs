namespace WaveMP.Core.Analysis.Services;

/// <summary>
/// How sure the players can be of the song segment of a file, as the admin sees it.
/// </summary>
public enum SongSegmentState
{
    /// <summary>
    /// The file waits for a (new) analysis.
    /// </summary>
    Pending,

    /// <summary>
    /// The admin corrected start or end.
    /// </summary>
    Corrected,

    /// <summary>
    /// Nothing points to an intro or outro: the whole file is the song.
    /// </summary>
    WholeFile,

    /// <summary>
    /// The analysis found the song and is sure of it; the players use it.
    /// </summary>
    Sure,

    /// <summary>
    /// The analysis found the song but is not sure of it; the players use the whole file.
    /// </summary>
    Unsure,

    /// <summary>
    /// The file did not match the other recording of the track.
    /// </summary>
    Mismatch,

    /// <summary>
    /// The file has no sound; the whole file counts as the song.
    /// </summary>
    NoSound,

    /// <summary>
    /// The sound could not be read; the whole file counts as the song.
    /// </summary>
    Failed,
}
