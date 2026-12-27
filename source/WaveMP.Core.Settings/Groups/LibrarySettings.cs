namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// Settings of the media library: how often the media folder is scanned, whether changes are watched, which files
/// belong to the library and whether lyrics are downloaded. The covers follow a fixed rule without settings; the
/// settings of earlier versions for them (cover names, artist picture names, cover rules) are removed on update.
/// Stored as the settings group <see cref="Key"/>; values missing in the stored JSON keep the defaults below.
/// Extensions are lower case without a dot.
/// </summary>
public sealed class LibrarySettings
{
    /// <summary>
    /// Key of the settings group.
    /// </summary>
    public const string Key = "library";

    /// <summary>
    /// Extension of lyrics files (<c>Song.lrc</c> next to <c>Song.mp3</c>). Always part of the library, so it cannot
    /// be one of the extensions below.
    /// </summary>
    public const string LyricsExtension = "lrc";

    /// <summary>
    /// Minutes between two periodic scans. The periodic scan always runs, also with the file watcher, because file
    /// system events are unreliable on network shares.
    /// </summary>
    public int ScanIntervalMinutes { get; init; } = 360;

    /// <summary>
    /// Watches the media folder for changes and scans changed folders shortly after.
    /// </summary>
    public bool FileWatcherEnabled { get; init; } = true;

    /// <summary>
    /// Extensions of audio files. <c>m4p</c> (copy-protected purchases of old music stores) is part of the list, so
    /// the scan and the import find such files and mark them as protected instead of ignoring them.
    /// </summary>
    public IReadOnlyList<string> AudioExtensions { get; init; } =
    [
        "mp3", "flac", "m4a", "aac", "ogg", "oga", "opus", "wav",
        "wma", "aif", "aiff", "ape", "wv", "mka", "mpc", "dsf",
        "m4p",
    ];

    public IReadOnlyList<string> VideoExtensions { get; init; } =
        ["mp4", "m4v", "mkv", "webm", "mov", "avi", "wmv", "mpg", "mpeg", "ts"];

    public IReadOnlyList<string> ImageExtensions { get; init; } = ["jpg", "jpeg", "png", "webp", "gif", "bmp"];

    /// <summary>
    /// Downloads the lyrics of tracks without lyrics from the online lyrics database LRCLIB (lrclib.net): for new
    /// tracks after scans and when an admin asks for a track. Off by default, because it sends the titles, artists and
    /// albums of the library to the service.
    /// </summary>
    public bool DownloadLyrics { get; init; }

    /// <summary>
    /// Whether Subsonic apps may download the original files of the tracks (the endpoint <c>download</c> of the
    /// Subsonic API, e.g. to keep them on the device). Off by default; streaming is always allowed.
    /// </summary>
    public bool SubsonicDownloads { get; init; }

    /// <summary>
    /// Genres that tag tools write where they know none, such as "Music" or "Unknown". A track whose genre is one of
    /// them (or empty) has no genre in the library, so it never shows under it, and the review lists it with the
    /// missing genre; the tags of the files stay as they are. Compared by their normalized names (see
    /// <see cref="Groups.PlaceholderGenres"/>), so "Misc." and "misc" are the same. The admin adds and removes entries.
    /// </summary>
    public IReadOnlyList<string> PlaceholderGenres { get; init; } = Groups.PlaceholderGenres.Defaults;
}
