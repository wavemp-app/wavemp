namespace WaveMP.Core.OnlineMetadata.Searches;

/// <summary>
/// What the admin searches a song by instead of its tags, e.g. in the review inbox, where the tags are often wrong or
/// missing. A missing term (<c>null</c>) is taken from the tags of the song. A blank title is taken from the tags as
/// well, because the search needs one; a blank artist or album leaves it out of the search.
/// </summary>
/// <param name="Title">The title to search for.</param>
/// <param name="Artist">The artist to search for.</param>
/// <param name="Album">The album to search for.</param>
public sealed record TrackSearchTerms(string? Title, string? Artist, string? Album)
{
    /// <summary>
    /// Searches by the tags of the song only.
    /// </summary>
    public static TrackSearchTerms FromTags { get; } = new(null, null, null);
}
