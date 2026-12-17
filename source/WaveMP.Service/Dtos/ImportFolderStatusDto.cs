namespace WaveMP.Service.Dtos;

/// <summary>
/// The state of the watched import folder.
/// </summary>
public sealed class ImportFolderStatusDto
{
    /// <summary>
    /// Path of the import folder in the container (IMPORT_PATH, /import by default).
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Whether it takes files, checked at the request.
    /// </summary>
    public required ImportFolderStateDto State { get; init; }

    /// <summary>
    /// Whether the file system reports new files; otherwise the folder is only looked into after the polling
    /// interval.
    /// </summary>
    public required bool FileEvents { get; init; }

    /// <summary>
    /// Files of the import folder that wait for the import pipeline or are being imported.
    /// </summary>
    public required int WaitingCount { get; init; }

    /// <summary>
    /// Files in the folder _failed of the import folder, without the text files that name the reasons.
    /// </summary>
    public required int FailedCount { get; init; }

    /// <summary>
    /// When the import folder was last looked into; null before the first look.
    /// </summary>
    public DateTimeOffset? LastCheckedAt { get; init; }
}
