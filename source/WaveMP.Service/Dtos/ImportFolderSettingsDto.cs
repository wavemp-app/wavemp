namespace WaveMP.Service.Dtos;

/// <summary>
/// Settings of the watched import folder.
/// </summary>
public sealed class ImportFolderSettingsDto
{
    /// <summary>
    /// Whether new files of the import folder are imported.
    /// </summary>
    public required bool Enabled { get; init; }

    /// <summary>
    /// Seconds between two looks into the import folder (10 to 3600); file system events wake the watcher earlier
    /// where the file system reports them.
    /// </summary>
    public required int PollingIntervalSeconds { get; init; }

    /// <summary>
    /// What happens to a file whose song is already in the library.
    /// </summary>
    public required ImportDuplicateHandlingDto DuplicateHandling { get; init; }
}
