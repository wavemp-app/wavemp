namespace WaveMP.Service.Dtos;

/// <summary>
/// The next songs of a radio.
/// </summary>
public sealed class RadioResultDto
{
    /// <summary>
    /// The songs in the order they play, at most as many as requested; empty only if the library has no matching song.
    /// Songs the client cannot play (e.g. a file that is gone since the last scan) are left out.
    /// </summary>
    public required IReadOnlyList<RadioTrackDto> Items { get; init; }
}
