using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Changes the settings of the media library. Missing or null values stay unchanged.
/// </summary>
public sealed class UpdateLibrarySettingsDto
{
    /// <summary>
    /// Minutes between two periodic scans; the scan is planned again at once.
    /// </summary>
    [Range(15, 1440)]
    public int? ScanIntervalMinutes { get; init; }

    /// <summary>
    /// Switches the file watcher on or off at once.
    /// </summary>
    public bool? FileWatcherEnabled { get; init; }

    /// <summary>
    /// Extensions of audio files (1 to 10 letters or digits; a leading dot is removed); applies to the next scan. The
    /// extension lrc belongs to lyrics files and is not allowed in any list.
    /// </summary>
    [MaxLength(50)]
    public IReadOnlyList<string>? AudioExtensions { get; init; }

    /// <summary>
    /// Extensions of video files; an extension may only be in one list.
    /// </summary>
    [MaxLength(50)]
    public IReadOnlyList<string>? VideoExtensions { get; init; }

    /// <summary>
    /// Extensions of pictures; may be empty.
    /// </summary>
    [MaxLength(50)]
    public IReadOnlyList<string>? ImageExtensions { get; init; }

    /// <summary>
    /// Switches the download of lyrics from LRCLIB on or off; switching it on starts the job lyrics-download.
    /// </summary>
    public bool? DownloadLyrics { get; init; }

    /// <summary>
    /// Allows or forbids Subsonic apps to download the original files of the tracks.
    /// </summary>
    public bool? SubsonicDownloads { get; init; }

    /// <summary>
    /// Replaces the placeholder genres (each up to 128 characters; white space is joined, empty entries and entries
    /// with the same normalized name as an earlier one are left out; may be empty). Applies at once to the whole
    /// library: tracks with a new placeholder lose their genre, tracks whose genre is no placeholder any more get the
    /// genre of their tags back.
    /// </summary>
    [MaxLength(50)]
    public IReadOnlyList<string>? PlaceholderGenres { get; init; }
}
