using System.Text;
using WaveMP.Core.Metadata.Texts;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Reads the text of imported files: UTF-8 (with or without byte order mark), UTF-16 with byte order mark, and Latin-1
/// for older M3U and CSV files that are no valid UTF-8.
/// </summary>
internal static class ImportTexts
{
    private static readonly UTF8Encoding _strictUtf8 = new(false, true);

    public static string Decode(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            return Encoding.UTF8.GetString(content[3..]);
        }

        if (content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return Encoding.Unicode.GetString(content[2..]);
        }

        if (content.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return Encoding.BigEndianUnicode.GetString(content[2..]);
        }

        try
        {
            return _strictUtf8.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(content);
        }
    }

    /// <summary>
    /// The text cleaned like a tag (see <see cref="MetadataText.Normalize"/>); <c>null</c> without content.
    /// </summary>
    public static string? Clean(string? text)
    {
        return MetadataText.Normalize(text);
    }

    /// <summary>
    /// The file name without folder and extension of a path or address, e.g. "Song" for
    /// <c>C:\Music\Song.mp3</c> or <c>file:///music/Song.mp3</c>; <c>null</c> if it has none.
    /// </summary>
    public static string? FileNameOf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string normalized = ImportedSongPaths.Normalize(path);
        int slash = normalized.LastIndexOf('/');
        string name = slash >= 0 ? normalized[(slash + 1)..] : normalized;
        int dot = name.LastIndexOf('.');
        return Clean(dot > 0 ? name[..dot] : name);
    }
}
