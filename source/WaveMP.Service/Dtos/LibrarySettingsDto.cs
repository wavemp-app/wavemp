namespace WaveMP.Service.Dtos;

/// <summary>
/// Settings of the media library.
/// </summary>
public sealed class LibrarySettingsDto
{
    /// <summary>
    /// Minutes between two periodic scans (15 to 1440). The periodic scan always runs.
    /// </summary>
    public required int ScanIntervalMinutes { get; init; }

    /// <summary>
    /// Watches the media folder for changes and scans changed folders shortly after.
    /// </summary>
    public required bool FileWatcherEnabled { get; init; }

    /// <summary>
    /// Extensions of audio files, lower case without dot.
    /// </summary>
    public required IReadOnlyList<string> AudioExtensions { get; init; }

    /// <summary>
    /// Extensions of video files, lower case without dot.
    /// </summary>
    public required IReadOnlyList<string> VideoExtensions { get; init; }

    /// <summary>
    /// Extensions of pictures (covers), lower case without dot.
    /// </summary>
    public required IReadOnlyList<string> ImageExtensions { get; init; }

    /// <summary>
    /// Downloads the lyrics of tracks without lyrics from the online lyrics database LRCLIB (lrclib.net): new tracks
    /// after scans, all tracks when it is switched on, and single tracks on request (DownloadTrackLyrics). Off by
    /// default, because titles, artists and albums of the library are sent to the service.
    /// </summary>
    public required bool DownloadLyrics { get; init; }

    /// <summary>
    /// Whether Subsonic apps may download the original files of the tracks (endpoint download of the Subsonic API under
    /// /rest). Off by default; streaming is always allowed.
    /// </summary>
    public required bool SubsonicDownloads { get; init; }

    /// <summary>
    /// Placeholder genres: genres that tag tools write where they know none (by default Music, Other, Unknown, Misc,
    /// Default and None). A track with such a genre, or with an empty one, has no genre in the library: it is listed
    /// under no genre, plays as a song of unknown genre on radios and shows the missing tag Genre in the review.
    /// Compared by their normalized names (case, accents and everything but letters and digits ignored). The tags of
    /// the files stay unchanged.
    /// </summary>
    public required IReadOnlyList<string> PlaceholderGenres { get; init; }
}
