namespace WaveMP.Service.Dtos;

/// <summary>
/// A wanted song and a song of the library side by side: title, artist, album and duration, each compared as the
/// import matches songs (names by their normalized forms, albums also without additions such as "(Deluxe Edition)",
/// durations within 3 seconds). Clients show the states as they are and compare nothing themselves.
/// </summary>
public sealed class SongComparisonDto
{
    public required FieldAgreementDto Title { get; init; }

    /// <summary>
    /// Same if one of the artists agrees.
    /// </summary>
    public required FieldAgreementDto Artist { get; init; }

    public required FieldAgreementDto Album { get; init; }

    public required FieldAgreementDto Duration { get; init; }
}
