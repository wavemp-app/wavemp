namespace WaveMP.Core.Devices.Playbacks;

/// <summary>
/// Why the last radio the active device started could not start.
/// </summary>
public enum RadioStartFailure
{
    /// <summary>
    /// The radio found no songs to play.
    /// </summary>
    Empty,

    /// <summary>
    /// The songs of the radio could not be requested.
    /// </summary>
    Error,
}
