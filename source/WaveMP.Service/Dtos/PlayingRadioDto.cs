namespace WaveMP.Service.Dtos;

/// <summary>
/// A radio that plays in a player: the radio and the name of what it starts from.
/// </summary>
public sealed class PlayingRadioDto
{
    public required RadioStationDto Station { get; init; }

    /// <summary>
    /// The name of the genre, mood or artist, or the title of the album or song, as shown; null for the personal radio
    /// and for a radio whose genre, mood, artist, album or song left the library.
    /// </summary>
    public required string? Name { get; init; }
}
