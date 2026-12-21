namespace WaveMP.Core.Organizing.Automatic;

/// <summary>
/// Why a song of the queue of automatic organizing waits, as the admin sees it.
/// </summary>
public enum AutoOrganizeWait
{
    /// <summary>
    /// Automatic organizing is switched off; the song waits until it is on again or the queue is cleared.
    /// </summary>
    Disabled,

    /// <summary>
    /// The delay after the last change of the song is not over yet.
    /// </summary>
    Delay,

    /// <summary>
    /// Nothing keeps the song from moving; it moves with the next round.
    /// </summary>
    Ready,

    /// <summary>
    /// The song plays on a device.
    /// </summary>
    Playing,

    /// <summary>
    /// A file of the song is being streamed.
    /// </summary>
    Streaming,

    /// <summary>
    /// The song is being transcoded.
    /// </summary>
    Transcoding,

    /// <summary>
    /// Another organize operation, the planning of a preview or a scan is running.
    /// </summary>
    Busy,

    /// <summary>
    /// The media folder of the song cannot be written.
    /// </summary>
    MediaReadOnly,

    /// <summary>
    /// The media folder of the song is switched off or missing.
    /// </summary>
    MediaUnavailable,

    /// <summary>
    /// The saved layout template cannot be used.
    /// </summary>
    TemplateInvalid,
}
