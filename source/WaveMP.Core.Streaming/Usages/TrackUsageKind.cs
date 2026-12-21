namespace WaveMP.Core.Streaming.Usages;

/// <summary>
/// How a song is in use right now, so its files must not move.
/// </summary>
public enum TrackUsageKind
{
    /// <summary>
    /// The song plays (or loads) on a device.
    /// </summary>
    Playing,

    /// <summary>
    /// A file of the song is being streamed, or was a moment ago.
    /// </summary>
    Streaming,

    /// <summary>
    /// The song is being transcoded.
    /// </summary>
    Transcoding,
}
