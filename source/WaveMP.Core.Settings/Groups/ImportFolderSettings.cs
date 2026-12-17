using System.Text.Json.Serialization;

namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// Settings of the watched import folder (<c>IMPORT_PATH</c>, <c>/import</c> in the container). Stored as the settings
/// group <see cref="Key"/>; values missing in the stored JSON keep the defaults below.
/// </summary>
public sealed class ImportFolderSettings
{
    /// <summary>
    /// Key of the settings group.
    /// </summary>
    public const string Key = "importFolder";

    /// <summary>
    /// Whether new files of the import folder are imported. On by default: without the mount of the folder nothing
    /// happens.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Seconds between two looks into the import folder. File system events wake the watcher earlier, but they are
    /// unreliable on network shares, so the folder is always looked into after this time as well.
    /// </summary>
    public int PollingIntervalSeconds { get; init; } = 60;

    /// <summary>
    /// What happens to a file whose song is already in the library. Stored as its name.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ImportDuplicateHandling>))]
    public ImportDuplicateHandling DuplicateHandling { get; init; } = ImportDuplicateHandling.Review;
}
