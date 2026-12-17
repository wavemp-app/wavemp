using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.Imports.Options;

/// <summary>
/// Settings of the import pipeline (configuration section <c>Imports</c>, e.g. <c>Imports__MaxFileBytes</c>). Files
/// wait in the folder <c>imports</c> of the data folder (see <see cref="DataPaths"/>) until they are in the library.
/// </summary>
public sealed class ImportOptions
{
    public const string SectionName = "Imports";
    public const string StagingFolderName = "imports";

    /// <summary>
    /// Absolute path of the staging folder, set from the data folder.
    /// </summary>
    public string StagingPath { get; set; } = DataPaths.DefaultDataPath + "/" + StagingFolderName;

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
