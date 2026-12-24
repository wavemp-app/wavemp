namespace WaveMP.Data.Entities;

/// <summary>
/// A file on its way into the library through the import pipeline: uploaded through the API or taken from the watched
/// import folder, or encoded from a ripped CD (see <see cref="CdRip"/>). An uploaded file waits in the staging folder
/// (<c>imports</c> in the data folder) until it is complete, a file of the import folder stays where it was dropped;
/// then the file is checked and
/// read, gets its place in a media source from the layout template, is moved there and is added to the library, where
/// it starts unreviewed. Entries stay after the end, so the profile that imported the file sees
/// the result, until they are removed or their time runs out. Each step is written before it happens, so an import
/// interrupted by a restart goes on where it stopped.
/// </summary>
public class ImportItem
{
    public Guid Id { get; set; }

    public required ImportOrigin Origin { get; set; }

    /// <summary>
    /// The profile that imported the file; <c>null</c> for imports without a profile or after the profile was deleted.
    /// </summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// The name of the file as it came in, e.g. <c>01 Song.flac</c>; the name of the file in the library comes from
    /// the layout template.
    /// </summary>
    public required string FileName { get; set; }

    /// <summary>
    /// Where the file lies in the import folder (relative, separated by <c>/</c>) for files of the import folder;
    /// <c>null</c> for uploads.
    /// </summary>
    public string? OriginPath { get; set; }

    /// <summary>
    /// Where a file of the import folder that was rejected or failed was put: into the folder <c>_failed</c> of the
    /// import folder (relative to the import folder, separated by <c>/</c>), next to a text file that names the
    /// reason. <c>null</c> otherwise.
    /// </summary>
    public string? FailedPath { get; set; }

    /// <summary>
    /// Whether the file is audio or video, by its extension.
    /// </summary>
    public required MediaFileKind Kind { get; set; }

    /// <summary>
    /// Size of the whole file in bytes.
    /// </summary>
    public required long Size { get; set; }

    /// <summary>
    /// Bytes of the file received so far; the file is complete when it reaches <see cref="Size"/>.
    /// </summary>
    public long ReceivedBytes { get; set; }

    public required ImportStatus Status { get; set; }

    /// <summary>
    /// The step the pipeline is at or stopped at; <c>null</c> while the file is uploaded or waits.
    /// </summary>
    public ImportStage? Stage { get; set; }

    /// <summary>
    /// Why the file was rejected or failed; <c>null</c> otherwise.
    /// </summary>
    public ImportErrorCode? ErrorCode { get; set; }

    /// <summary>
    /// The media source the file goes to; chosen when the import starts or by the pipeline. No foreign key: the entry
    /// outlives a removed source.
    /// </summary>
    public Guid? SourceId { get; set; }

    /// <summary>
    /// Where the file goes in its media source (relative, separated by <c>/</c>), from the layout template; set before
    /// the file is moved there.
    /// </summary>
    public string? TargetPath { get; set; }

    /// <summary>
    /// The song the file became part of; <c>null</c> until it was added to the library or after the song was removed.
    /// </summary>
    public Guid? TrackId { get; set; }

    /// <summary>
    /// A song of the library that was already there with the same artist and title and a similar duration; a hint
    /// for the review, nothing is merged.
    /// </summary>
    public Guid? DuplicateTrackId { get; set; }

    /// <summary>
    /// The result of the lookup of the metadata in the online services; <c>null</c> before it.
    /// </summary>
    public ImportLookupStatus? LookupStatus { get; set; }

    /// <summary>
    /// How well the best match of the lookup agrees with the song, from 0 to 100; <c>null</c> without a match.
    /// </summary>
    public int? LookupScore { get; set; }

    /// <summary>
    /// The MusicBrainz recording of the best match of the lookup; <c>null</c> without a match.
    /// </summary>
    public Guid? LookupRecordingId { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// The last change: received bytes, a new step or the end; stale uploads are found by it.
    /// </summary>
    public required DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// When the import ended (imported, rejected or failed); <c>null</c> before.
    /// </summary>
    public DateTimeOffset? CompletedAt { get; set; }
}
