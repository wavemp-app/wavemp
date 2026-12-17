namespace WaveMP.Service.Dtos;

/// <summary>
/// A file on its way into the library through the import pipeline, with its progress and result.
/// </summary>
public sealed class ImportDto
{
    public required Guid Id { get; init; }

    public required ImportOriginDto Origin { get; init; }

    /// <summary>
    /// The profile that imported the file; null for imports without a profile or after the profile was deleted.
    /// </summary>
    public Guid? UserId { get; init; }

    /// <summary>
    /// The name of the file as it came in; the name in the library comes from the layout template.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    /// Where the file lay in the import folder (relative, with /) for files of the import folder; null for uploads.
    /// </summary>
    public string? OriginPath { get; init; }

    /// <summary>
    /// Where a file of the import folder that was rejected or failed was put: into the folder _failed of the import
    /// folder (relative to the import folder, with /), next to a text file that names the reason. Null otherwise.
    /// </summary>
    public string? FailedPath { get; init; }

    /// <summary>
    /// Audio or Video, by the extension of the file.
    /// </summary>
    public required MediaFileKindDto Kind { get; init; }

    /// <summary>
    /// Size of the whole file in bytes; for a file of a multipart form 0 until it is received.
    /// </summary>
    public required long SizeBytes { get; init; }

    /// <summary>
    /// Bytes received so far. An upload in parts goes on with the part that starts here.
    /// </summary>
    public required long ReceivedBytes { get; init; }

    public required ImportStatusDto Status { get; init; }

    /// <summary>
    /// The step of the pipeline the file is at (Processing) or stopped at (Rejected, Failed); null otherwise.
    /// </summary>
    public ImportStageDto? Stage { get; init; }

    /// <summary>
    /// Why the file was rejected or failed; null otherwise.
    /// </summary>
    public ImportErrorCodeDto? ErrorCode { get; init; }

    /// <summary>
    /// The place of the file in its media source after the layout template (relative, with /); null before it is
    /// known.
    /// </summary>
    public string? TargetPath { get; init; }

    /// <summary>
    /// The song the file became part of; null until it is in the library or after the song was removed. New songs
    /// start unreviewed, so they are listed in the review inbox.
    /// </summary>
    public Guid? TrackId { get; init; }

    /// <summary>
    /// A song that was already in the library with the same artist and title and a similar duration; a hint for the
    /// review, nothing is merged.
    /// </summary>
    public Guid? DuplicateTrackId { get; init; }

    /// <summary>
    /// The result of the lookup of the metadata in the online services; null before it.
    /// </summary>
    public ImportLookupDto? Lookup { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }

    /// <summary>
    /// When the import ended (Imported, Rejected or Failed); null before.
    /// </summary>
    public DateTimeOffset? CompletedAt { get; init; }
}
