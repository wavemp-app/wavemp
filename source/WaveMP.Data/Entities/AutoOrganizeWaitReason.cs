namespace WaveMP.Data.Entities;

/// <summary>
/// Why a song of the queue of automatic organizing was not moved at its last attempt. Stored as its name.
/// </summary>
public enum AutoOrganizeWaitReason
{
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
