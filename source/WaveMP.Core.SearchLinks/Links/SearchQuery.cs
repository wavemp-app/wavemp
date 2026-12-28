namespace WaveMP.Core.SearchLinks.Links;

/// <summary>
/// The search terms of a song or an album: artist and title (album title for an album), separated by a space.
/// </summary>
public static class SearchQuery
{
    /// <summary>
    /// "Artist Title", or the title alone without an artist; runs of white space become one space.
    /// </summary>
    public static string Of(string? artist, string title)
    {
        string text = string.IsNullOrWhiteSpace(artist) ? title : $"{artist} {title}";
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
