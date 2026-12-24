using System.Globalization;

namespace WaveMP.Core.Playlists.Imports.Formats;

/// <summary>
/// The songs of the fixed playlist formats: what the file names, else artist and title from the file name of the path.
/// </summary>
internal static class ImportedSongs
{
    /// <summary>
    /// The song of an entry; <c>null</c> if it has neither a title nor a path with a file name.
    /// </summary>
    /// <param name="title">The title the entry names, or a display text "Artist - Title" if
    /// <paramref name="titleIsDisplay"/>.</param>
    /// <param name="artist">The artist the entry names.</param>
    /// <param name="album">The album the entry names.</param>
    /// <param name="duration">The duration.</param>
    /// <param name="path">The path or address.</param>
    /// <param name="titleIsDisplay">Whether the title may hold the artist as well, as "Artist - Title".</param>
    public static ImportedSong? Of(
        string? title,
        string? artist,
        string? album,
        TimeSpan? duration,
        string? path,
        bool titleIsDisplay = false)
    {
        string? cleanPath = ImportTexts.Clean(path);
        string? songTitle = ImportTexts.Clean(title);
        string? songArtist = ImportTexts.Clean(artist);
        if (songTitle is not null && titleIsDisplay && songArtist is null)
        {
            (string? displayArtist, string? displayTitle) = ImportedFileNames.SplitDisplay(songTitle);
            songArtist = displayArtist;
            songTitle = displayTitle;
        }

        if (songTitle is null)
        {
            (string? fileArtist, string? fileTitle) = ImportedFileNames.FromPath(cleanPath);
            songTitle = fileTitle;
            songArtist ??= fileArtist;
        }

        return songTitle is null
            ? null
            : new ImportedSong(
                songTitle,
                songArtist is null ? [] : [songArtist],
                ImportTexts.Clean(album),
                duration,
                cleanPath);
    }

    /// <summary>
    /// A duration in milliseconds as the formats write it (an integer or decimal number); <c>null</c> if it is no
    /// positive number.
    /// </summary>
    public static TimeSpan? Milliseconds(string? value)
    {
        return double.TryParse(value?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double amount)
            && amount > 0
            && amount < TimeSpan.MaxValue.TotalMilliseconds
                ? TimeSpan.FromMilliseconds(amount)
                : null;
    }

    /// <summary>
    /// A duration in seconds; <c>null</c> if it is no positive number (e.g. -1 for unknown).
    /// </summary>
    public static TimeSpan? Seconds(string? value)
    {
        return double.TryParse(value?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double amount)
            && amount > 0
            && amount < TimeSpan.MaxValue.TotalSeconds
                ? TimeSpan.FromSeconds(amount)
                : null;
    }

    /// <summary>
    /// The playlist of the songs that are not <c>null</c>, named by the file or by its file name.
    /// </summary>
    public static ImportedPlaylist Playlist(string? name, string defaultName, IEnumerable<ImportedSong?> songs)
    {
        return new ImportedPlaylist(ImportTexts.Clean(name) ?? defaultName, [.. songs.OfType<ImportedSong>()]);
    }
}
