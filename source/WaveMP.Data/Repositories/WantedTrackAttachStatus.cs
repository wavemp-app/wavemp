namespace WaveMP.Data.Repositories;

public enum WantedTrackAttachStatus
{
    /// <summary>
    /// The entries of the wanted song refer to the track now, and the wanted song is gone.
    /// </summary>
    Attached,

    /// <summary>
    /// The wanted song does not exist (any more), e.g. because its track was attached in the meantime.
    /// </summary>
    WantedTrackNotFound,

    /// <summary>
    /// The track does not exist (any more); nothing changed.
    /// </summary>
    TrackNotFound,
}
