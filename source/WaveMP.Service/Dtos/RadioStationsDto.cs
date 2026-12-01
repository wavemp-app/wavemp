namespace WaveMP.Service.Dtos;

/// <summary>
/// The radios offered to the profile besides its personal radio, each kind the most relevant first: those the profile
/// listens to most, then those with the most songs of the library.
/// </summary>
public sealed class RadioStationsDto
{
    /// <summary>
    /// Radios by genre, at most 8.
    /// </summary>
    public required IReadOnlyList<RadioStationOptionDto> Genres { get; init; }

    /// <summary>
    /// Radios by mood, at most 8; empty if the songs have no moods.
    /// </summary>
    public required IReadOnlyList<RadioStationOptionDto> Moods { get; init; }

    /// <summary>
    /// Radios by artist, at most 8.
    /// </summary>
    public required IReadOnlyList<RadioStationOptionDto> Artists { get; init; }
}
