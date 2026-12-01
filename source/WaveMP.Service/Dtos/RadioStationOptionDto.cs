namespace WaveMP.Service.Dtos;

/// <summary>
/// A genre, mood or artist offered as radio.
/// </summary>
public sealed class RadioStationOptionDto
{
    /// <summary>
    /// What the radio starts from: Genre, Mood or Artist.
    /// </summary>
    public required RadioStationKindDto Kind { get; init; }

    /// <summary>
    /// The id of the genre, mood or artist, the seedId of the radio.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// The name of the genre, mood or artist as shown.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Number of songs of the library with it.
    /// </summary>
    public required int TrackCount { get; init; }
}
