namespace WaveMP.Data.Entities;

/// <summary>
/// What started a job run. Stored as its name.
/// </summary>
public enum JobRunTrigger
{
    /// <summary>
    /// The periodic schedule of the job.
    /// </summary>
    Schedule,

    /// <summary>
    /// An admin, through the API.
    /// </summary>
    Manual,

    /// <summary>
    /// The file watcher after changes in the media folder.
    /// </summary>
    FileWatcher,

    /// <summary>
    /// A library scan that finished, e.g. to prepare the covers of the changed library.
    /// </summary>
    LibraryScan,

    /// <summary>
    /// A change of a cover rule of an earlier version; there are no cover rules any more, the value stays for the runs
    /// in the history.
    /// </summary>
    CoverRule,

    /// <summary>
    /// A change of the settings, e.g. switching on the download of lyrics.
    /// </summary>
    Settings,
}
