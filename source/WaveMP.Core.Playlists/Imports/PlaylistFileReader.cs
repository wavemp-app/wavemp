using WaveMP.Core.Playlists.Names;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Reads the playlists of an imported file by its content: an export of the Apple music app, an M3U or M3U8 playlist or
/// a CSV table (see the parsers). The name of a playlist that the file does not name is the file name without its
/// extension. Playlists without songs are left out; a file with more playlists or songs than the limits allow is not
/// read.
/// </summary>
public static class PlaylistFileReader
{
    /// <summary>
    /// Name of a playlist whose file names neither the playlist nor itself.
    /// </summary>
    public const string FallbackName = "Imported playlist";

    public static PlaylistFileResult Read(
        ReadOnlySpan<byte> content,
        string? fileName,
        int maxPlaylists,
        int maxSongs)
    {
        string text = ImportTexts.Decode(content);
        string name = ImportTexts.FileNameOf(fileName) ?? FallbackName;
        PlaylistFileFormat format;
        IReadOnlyList<ImportedPlaylist>? playlists;
        if (AppleMusicLibraryParser.Recognizes(text))
        {
            format = PlaylistFileFormat.AppleMusicLibrary;
            playlists = AppleMusicLibraryParser.Parse(text);
        }
        else if (M3uPlaylistParser.Recognizes(text) || IsM3uName(fileName))
        {
            format = PlaylistFileFormat.M3u;
            playlists = [M3uPlaylistParser.Parse(text, name)];
        }
        else
        {
            format = PlaylistFileFormat.Csv;
            playlists = CsvPlaylistParser.Parse(text, name);
        }

        if (playlists is null)
        {
            return PlaylistFileResult.Of(PlaylistFileStatus.Unrecognized);
        }

        List<ImportedPlaylist> withSongs = [.. playlists
            .Where(playlist => playlist.Songs.Count > 0)
            .Select(playlist => playlist with { Name = PlaylistNameOf(playlist.Name) })];
        if (withSongs.Count == 0)
        {
            return PlaylistFileResult.Of(PlaylistFileStatus.Empty);
        }

        if (withSongs.Count > maxPlaylists || withSongs.Sum(playlist => playlist.Songs.Count) > maxSongs)
        {
            return PlaylistFileResult.Of(PlaylistFileStatus.TooLarge);
        }

        return new PlaylistFileResult(PlaylistFileStatus.Ok, new PlaylistFile(format, withSongs));
    }

    /// <summary>
    /// The name as a playlist may have it: cut to <see cref="PlaylistNames.MaxLength"/> characters.
    /// </summary>
    internal static string PlaylistNameOf(string name)
    {
        if (name.Length <= PlaylistNames.MaxLength)
        {
            return name;
        }

        int length = char.IsHighSurrogate(name[PlaylistNames.MaxLength - 1])
            ? PlaylistNames.MaxLength - 1
            : PlaylistNames.MaxLength;
        return name[..length].TrimEnd();
    }

    private static bool IsM3uName(string? fileName)
    {
        return fileName is not null
            && (fileName.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase));
    }
}
