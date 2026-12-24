namespace WaveMP.Data.Entities;

/// <summary>
/// A ripped audio CD on its way into the library: a desktop app reads the disc, sends its table of contents (with its
/// CD-Text, if any) and its tracks as WAV files, and the server does the rest. It looks the disc up by its MusicBrainz
/// disc ID (CD-Text is the fallback), encodes every track to FLAC with ffmpeg, writes the tags and hands the files to
/// the import pipeline (an <see cref="ImportItem"/> of origin <see cref="ImportOrigin.Cd"/> each). Once their imports
/// ended, the front cover of the release becomes the picture of the album, if it has none. The WAV files wait in the
/// folder <c>cd-rips</c> of the data folder until they are encoded. Each step is written before it happens, so a rip
/// interrupted by a restart goes on where it stopped. Entries stay after the end until they are removed or their time
/// runs out.
/// </summary>
public class CdRip
{
    public Guid Id { get; set; }

    /// <summary>
    /// The profile that ripped the disc; <c>null</c> after the profile was deleted.
    /// </summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// The disc ID of MusicBrainz, computed from the table of contents (28 characters).
    /// </summary>
    public required string DiscId { get; set; }

    /// <summary>
    /// The number of the first track of the disc, usually 1.
    /// </summary>
    public required int FirstTrack { get; set; }

    /// <summary>
    /// The start of the lead-out in sectors (1/75 second), counted like the offsets of the tracks: with the 150 sectors
    /// of the lead-in.
    /// </summary>
    public required int LeadOutOffset { get; set; }

    /// <summary>
    /// The album title of the CD-Text of the disc; <c>null</c> without one.
    /// </summary>
    public string? CdTextAlbumTitle { get; set; }

    /// <summary>
    /// The performer of the album in the CD-Text of the disc; <c>null</c> without one.
    /// </summary>
    public string? CdTextAlbumPerformer { get; set; }

    public required CdRipStatus Status { get; set; }

    /// <summary>
    /// The step the rip is at (<see cref="CdRipStatus.Processing"/>) or failed at; <c>null</c> otherwise.
    /// </summary>
    public CdRipStage? Stage { get; set; }

    /// <summary>
    /// Why the rip failed; <c>null</c> otherwise.
    /// </summary>
    public CdRipErrorCode? ErrorCode { get; set; }

    /// <summary>
    /// The result of the lookup of the disc at MusicBrainz; <c>null</c> before it.
    /// </summary>
    public CdRipLookupStatus? LookupStatus { get; set; }

    /// <summary>
    /// Where the tags of the files came from; <c>null</c> before the lookup.
    /// </summary>
    public CdRipMetadataSource? MetadataSource { get; set; }

    /// <summary>
    /// The MusicBrainz release the disc was found as; <c>null</c> without a match.
    /// </summary>
    public Guid? ReleaseId { get; set; }

    /// <summary>
    /// The album title written into the files; <c>null</c> before the lookup or if none is known.
    /// </summary>
    public string? AlbumTitle { get; set; }

    /// <summary>
    /// The album artist written into the files; <c>null</c> before the lookup or if none is known.
    /// </summary>
    public string? AlbumArtist { get; set; }

    /// <summary>
    /// What happened to the front cover of the release; <c>null</c> before the rip is done.
    /// </summary>
    public CdRipCoverStatus? CoverStatus { get; set; }

    /// <summary>
    /// The album the imported tracks became part of; <c>null</c> until the imports ended or after the album was
    /// removed.
    /// </summary>
    public Guid? AlbumId { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// The last change: an uploaded track, a new step or the end; stale rips are found by it.
    /// </summary>
    public required DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// When the rip ended (<see cref="CdRipStatus.Completed"/> or <see cref="CdRipStatus.Failed"/>); <c>null</c>
    /// before.
    /// </summary>
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>
    /// The audio tracks of the disc in their order.
    /// </summary>
    public List<CdRipTrack> Tracks { get; set; } = [];
}
