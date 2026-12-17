using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.Imports.Options;

/// <summary>
/// Settings of the import pipeline (configuration section <c>Imports</c>, e.g. <c>Imports__MaxFileBytes</c>).
/// Uploaded files wait in the folder <c>imports</c> of the data folder (see <see cref="DataPaths"/>) until they are in
/// the library; the watched import folder comes from <c>IMPORT_PATH</c>.
/// </summary>
public sealed class ImportOptions
{
    public const string SectionName = "Imports";
    public const string StagingFolderName = "imports";

    /// <summary>
    /// Environment variable with the path of the watched import folder.
    /// </summary>
    public const string FolderPathVariable = "IMPORT_PATH";

    /// <summary>
    /// The import folder in the container, the mount point of a folder or share of the NAS.
    /// </summary>
    public const string DefaultFolderPath = "/import";

    /// <summary>
    /// Absolute path of the staging folder, set from the data folder.
    /// </summary>
    public string StagingPath { get; set; } = DataPaths.DefaultDataPath + "/" + StagingFolderName;

    /// <summary>
    /// Absolute path of the watched import folder, set from <c>IMPORT_PATH</c> (default <c>/import</c>; relative paths
    /// against the content root).
    /// </summary>
    public string FolderPath { get; set; } = DefaultFolderPath;

    /// <summary>
    /// How long a file of the import folder must keep its size and time of change before it is taken: a file that is
    /// still being copied changes in the meantime.
    /// </summary>
    public TimeSpan FolderSettleTime { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Largest file an import takes, in bytes (50 GiB by default).
    /// </summary>
    public long MaxFileBytes { get; set; } = 50L * 1024 * 1024 * 1024;

    /// <summary>
    /// How long an upload may pause before it fails and its part is deleted.
    /// </summary>
    public TimeSpan UploadTimeout { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// How long finished imports stay in the list.
    /// </summary>
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// Time from the start of the service to the first round of the pipeline (imports left from the last run).
    /// </summary>
    public TimeSpan StartupDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Longest wait between two rounds of the pipeline without a new file; it also expires stale uploads and drops old
    /// entries.
    /// </summary>
    public TimeSpan IdleInterval { get; set; } = TimeSpan.FromMinutes(1);
}
