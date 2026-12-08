using System.Text.RegularExpressions;
using WaveMP.Core.Metadata.Artists;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Metadata.Matches;

/// <summary>
/// The normalized forms a song is compared by (see <see cref="SongMatcher"/>): its title, its title without the
/// additions after it (e.g. "Song (Radio Edit)" or "Song - Remastered 2011" as "Song"), its artists one by one and as
/// one text, its album with and without additions, and its duration. Names are normalized like everywhere in the
/// library (see <see cref="NameKeys"/>), and their symbol variants (see <see cref="SearchKeys"/>) count as well, so
/// "P!nk" and "Pink" agree.
/// </summary>
public sealed partial record SongKeys
{
    private static readonly char[] _listSeparators = [',', ';', '&', '/'];

    private SongKeys(
        string title,
        IReadOnlySet<string> titles,
        string? baseTitle,
        IReadOnlySet<string> artists,
        string? album,
        string? baseAlbum,
        TimeSpan? duration)
    {
        Title = title;
        Titles = titles;
        BaseTitle = baseTitle;
        Artists = artists;
        Album = album;
        BaseAlbum = baseAlbum;
        Duration = duration;
    }

    /// <summary>
    /// The normalized title; empty for a title without content.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// The normalized title and its symbol variant.
    /// </summary>
    public IReadOnlySet<string> Titles { get; }

    /// <summary>
    /// The normalized title without the additions after it; <c>null</c> if it has none.
    /// </summary>
    public string? BaseTitle { get; }

    /// <summary>
    /// The normalized names of the artists one by one and as one text, with their symbol variants; empty without
    /// artist.
    /// </summary>
    public IReadOnlySet<string> Artists { get; }

    /// <summary>
    /// The normalized album; <c>null</c> if unknown.
    /// </summary>
    public string? Album { get; }

    /// <summary>
    /// The normalized album without the additions after it, e.g. "(Deluxe Edition)".
    /// </summary>
    public string? BaseAlbum { get; }

    public TimeSpan? Duration { get; }

    /// <summary>
    /// The normalized name of the first artist; <c>null</c> without artist.
    /// </summary>
    public string? FirstArtist { get; private init; }

    public static SongKeys Of(SongValues song)
    {
        ArgumentNullException.ThrowIfNull(song);
        string title = NameKeys.Of(song.Title) ?? string.Empty;
        HashSet<string> titles = new(StringComparer.Ordinal);
        AddKeys(titles, song.Title);

        string? baseTitle = NameKeys.Of(WithoutAdditions(song.Title));
        HashSet<string> artists = new(StringComparer.Ordinal);
        string? first = null;
        foreach (string text in song.Artists)
        {
            AddKeys(artists, text);
            foreach (ArtistName artist in ArtistNames.Split(text))
            {
                first ??= NameKeys.Of(artist.Name);
                AddKeys(artists, artist.Name);
            }

            // Lists of artists in one text that tags would not split, e.g. "Daft Punk, Pharrell Williams" of a CSV
            // file, count by their parts as well; the text as a whole stays, so "Earth, Wind & Fire" still agrees.
            foreach (string part in text.Split(_listSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                AddKeys(artists, part);
            }

            first ??= NameKeys.Of(text);
        }

        string? album = NameKeys.Of(song.Album);
        string? baseAlbum = NameKeys.Of(WithoutAdditions(song.Album)) ?? album;
        TimeSpan? duration = song.Duration is { } value && value > TimeSpan.Zero ? value : null;
        return new SongKeys(
            title,
            titles,
            baseTitle is not null && baseTitle != title ? baseTitle : null,
            artists,
            album,
            baseAlbum,
            duration)
        {
            FirstArtist = first,
        };
    }

    /// <summary>
    /// The text without what follows its first " - ", "(" or "[" (e.g. "Song (Live)" becomes "Song"), or the text
    /// itself if nothing would be left.
    /// </summary>
    internal static string? WithoutAdditions(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        Match addition = AdditionPattern().Match(text);
        if (!addition.Success)
        {
            return text;
        }

        string start = text[..addition.Index].Trim();
        return NameKeys.Of(start) is null ? text : start;
    }

    private static void AddKeys(HashSet<string> keys, string? name)
    {
        if (NameKeys.Of(name) is { } key)
        {
            keys.Add(key);
        }

        if (SearchKeys.Variant(name) is { } variant)
        {
            keys.Add(variant);
        }
    }

    [GeneratedRegex(@"\s[-–—]\s|[(\[]", RegexOptions.CultureInvariant)]
    private static partial Regex AdditionPattern();
}
