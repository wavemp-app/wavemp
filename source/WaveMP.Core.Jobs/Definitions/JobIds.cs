namespace WaveMP.Core.Jobs.Definitions;

/// <summary>
/// Stable ids of all background jobs. They name the jobs in the API and in the run history.
/// </summary>
public static class JobIds
{
    /// <summary>
    /// Scans the media folder and updates the library.
    /// </summary>
    public const string LibraryScan = "library-scan";

    /// <summary>
    /// Prepares the scaled covers after a scan and removes those of changed or removed pictures from the cache.
    /// </summary>
    public const string CoverCache = "cover-cache";

    /// <summary>
    /// Exports the database into the backup folder, every day and when an admin starts it.
    /// </summary>
    public const string DatabaseBackup = "database-backup";

    /// <summary>
    /// Downloads the lyrics of tracks without lyrics from the online lyrics database, after scans and when the
    /// download is switched on.
    /// </summary>
    public const string LyricsDownload = "lyrics-download";

    /// <summary>
    /// Checks the library for problems (missing covers and tags, duplicates, unreadable files, ...) after every scan
    /// and when an admin starts it.
    /// </summary>
    public const string LibraryCheck = "library-check";

    /// <summary>
    /// Organizes the media files: plans the preview of reorganizing the library by the layout template and runs the
    /// organize operations an admin confirmed (moves, tags, undos). Started by the organize endpoints only.
    /// </summary>
    public const string LibraryOrganize = "library-organize";

    /// <summary>
    /// Finds where the real song lies in new and changed audio files and videos (without intro, outro and cut parts)
    /// and measures their loudness, after scans and when an admin asks for a song or the library to be analyzed again.
    /// </summary>
    public const string SongAnalysis = "song-analysis";

    /// <summary>
    /// Cleans up the trash of the media folders: deletes the files whose time in the trash ran out, records files
    /// without entry and drops entries without file; periodically and when an admin starts it.
    /// </summary>
    public const string TrashCleanup = "trash-cleanup";

    /// <summary>
    /// Looks up the missing genres of songs online and proposes them in the review inbox (or applies them, if the admin
    /// asks for it), periodically while the lookup is switched on, when it is switched on and when an admin starts it.
    /// </summary>
    public const string GenreLookup = "genre-lookup";
}
