namespace WaveMP.Service.Dtos;

/// <summary>
/// A radio: what it starts from and, except for the personal radio, the id of its genre, mood, artist, album or song.
/// </summary>
public sealed class RadioStationDto
{
    /// <summary>
    /// What the radio starts from.
    /// </summary>
    public required RadioStationKindDto Kind { get; init; }

    /// <summary>
    /// The id of the genre, mood, artist, album or song; required for every kind except Personal, which ignores it.
    /// </summary>
    public Guid? SeedId { get; init; }
}
