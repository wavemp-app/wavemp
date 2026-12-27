namespace WaveMP.Core.Radio.Genres;

/// <summary>
/// How far a genre is from the genres a radio starts from (see <see cref="GenreFamilies"/>).
/// </summary>
public enum GenreDistance
{
    /// <summary>
    /// The same genre (the same normalized name).
    /// </summary>
    Same,

    /// <summary>
    /// A related genre: one of the same family, e.g. Industrial Metal or Hard Rock for Metal.
    /// </summary>
    Close,

    /// <summary>
    /// A genre of other families only, e.g. Alternative Pop for Metal.
    /// </summary>
    Far,

    /// <summary>
    /// Not known: the song has no genre (also a placeholder genre such as "Music"), or WaveMP does not know its genre.
    /// </summary>
    Unknown,
}
