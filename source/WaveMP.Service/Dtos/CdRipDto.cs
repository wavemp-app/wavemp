namespace WaveMP.Service.Dtos;

/// <summary>
/// A ripped audio CD on its way into the library, with its tracks, progress and result.
/// </summary>
public sealed class CdRipDto
{
    public required Guid Id { get; init; }

    /// <summary>
    /// The profile that ripped the disc; null after the profile was deleted.
    /// </summary>
    public Guid? UserId { get; init; }

    /// <summary>
    /// The disc ID of MusicBrainz, computed from the table of contents (28 characters).
    /// </summary>
    public required string DiscId { get; init; }

    public required CdRipStatusDto Status { get; init; }

    /// <summary>
    /// The step the rip is at (Processing); null otherwise.
    /// </summary>
    public CdRipStageDto? Stage { get; init; }

    /// <summary>
    /// Why the rip failed; null otherwise.
    /// </summary>
    public CdRipErrorCodeDto? ErrorCode { get; init; }

    /// <summary>
    /// The result of the lookup of the disc; null before it.
    /// </summary>
    public CdRipLookupDto? Lookup { get; init; }

    /// <summary>
    /// The album title written into the files; null before the lookup or if none is known.
    /// </summary>
    public string? AlbumTitle { get; init; }

    /// <summary>
    /// The album artist written into the files; null before the lookup or if none is known.
    /// </summary>
    public string? AlbumArtist { get; init; }

    /// <summary>
    /// The album the imported tracks became part of; null until the rip is completed or if none.
    /// </summary>
    public Guid? AlbumId { get; init; }

    /// <summary>
    /// What happened to the front cover of the release; null before it is known.
    /// </summary>
    public CdRipCoverStatusDto? CoverStatus { get; init; }

    /// <summary>
    /// The audio tracks of the disc in their order.
    /// </summary>
    public required IReadOnlyList<CdRipTrackDto> Tracks { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }

    /// <summary>
    /// When the rip ended (Completed or Failed); null before.
    /// </summary>
    public DateTimeOffset? CompletedAt { get; init; }
}
