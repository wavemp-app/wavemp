namespace WaveMP.Service.Dtos;

/// <summary>
/// Changes a wanted song.
/// </summary>
public sealed class UpdateWantedTrackDto
{
    /// <summary>
    /// True marks the song as "will not be added", false as wanted again. Unchanged if missing.
    /// </summary>
    public bool? Declined { get; init; }
}
