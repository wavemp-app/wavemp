using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.CdRips.Options;

/// <summary>
/// Settings of the ripped CDs (configuration section <c>CdRips</c>, e.g. <c>CdRips__UploadTimeout</c>). The WAV files
/// wait in the folder <c>cd-rips</c> of the data folder (see <see cref="DataPaths"/>) until they are encoded.
/// </summary>
public sealed class CdRipOptions
{
    public const string SectionName = "CdRips";
    public const string FolderName = "cd-rips";

    /// <summary>
    /// Absolute path of the folder of the WAV files, set from the data folder.
    /// </summary>
    public string StagingPath { get; set; } = DataPaths.DefaultDataPath + "/" + FolderName;

    /// <summary>
    /// How long a rip may wait for its next WAV file before it fails and its files are deleted.
    /// </summary>
    public TimeSpan UploadTimeout { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// How long finished rips stay in the list.
    /// </summary>
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// How much the length of a WAV file may differ from the length of its track in the table of contents, e.g. for a
    /// pregap the ripper added to the track.
    /// </summary>
    public TimeSpan TrackLengthTolerance { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Longest time ffmpeg may take to encode one track.
    /// </summary>
    public TimeSpan EncodingTimeout { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Time from the start of the service to the first round (rips left from the last run).
    /// </summary>
    public TimeSpan StartupDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Longest wait between two rounds without a new rip; it also expires stale uploads and drops old entries.
    /// </summary>
    public TimeSpan IdleInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How often a rip whose files are in the import pipeline looks whether their imports ended.
    /// </summary>
    public TimeSpan ImportCheckInterval { get; set; } = TimeSpan.FromSeconds(5);
}
