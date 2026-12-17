namespace WaveMP.Service.Dtos;

/// <summary>
/// A file of the media folder in the trash. It lies in the trash folder <c>.wavemp-trash</c> of its media source until
/// it is restored, deleted for good, or its time in the trash runs out.
/// </summary>
public sealed class TrashedFileDto
{
    public required Guid Id { get; init; }

    /// <summary>
    /// The media source the file belongs to.
    /// </summary>
    public required Guid SourceId { get; init; }

    /// <summary>
    /// Name of the media source; null if the source no longer exists (the next clean-up of the trash drops the entry).
    /// </summary>
    public required string? SourceName { get; init; }

    /// <summary>
    /// Where the file was, relative to the folder of its source, with <c>/</c> as separator; restoring puts it back
    /// there.
    /// </summary>
    public required string OriginalPath { get; init; }

    /// <summary>
    /// The name of the file, the last part of the original path.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    /// The folder of the original path relative to the folder of the source; empty for the folder of the source
    /// itself.
    /// </summary>
    public required string DirectoryPath { get; init; }

    public required long SizeBytes { get; init; }

    public required TrashReasonDto Reason { get; init; }

    /// <summary>
    /// When the file was moved into the trash.
    /// </summary>
    public required DateTimeOffset TrashedAt { get; init; }

    /// <summary>
    /// When the clean-up of the trash deletes the file for good, by the current settings; the clean-up runs every six
    /// hours, so the file may stay a little longer.
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; init; }
}
