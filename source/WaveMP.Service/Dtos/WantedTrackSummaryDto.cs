namespace WaveMP.Service.Dtos;

/// <summary>
/// A song a playlist wants although the library has no file of it (a song of an imported playlist the library did not
/// have). It keeps its place in the playlist, is shown greyed out and is not played; when a scan finds its file, the
/// entry refers to the track of the file.
/// </summary>
public sealed class WantedTrackSummaryDto
{
    /// <summary>
    /// Id of the wanted song; the track a scan creates for its file gets the same id.
    /// </summary>
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    /// <summary>
    /// The artists as imported, as one text; null if unknown.
    /// </summary>
    public string? Artist { get; init; }

    /// <summary>
    /// The album as imported; null if unknown.
    /// </summary>
    public string? Album { get; init; }

    /// <summary>
    /// Duration as imported in milliseconds; null if unknown.
    /// </summary>
    public long? DurationMilliseconds { get; init; }

    /// <summary>
    /// Whether an admin marked the song as "will not be added". It stays in the playlist; clients show a mark.
    /// </summary>
    public required bool Declined { get; init; }
}
