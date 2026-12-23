namespace WaveMP.Service.Dtos;

/// <summary>
/// What a song was searched by in MusicBrainz: the terms of the request where given, otherwise its tags.
/// </summary>
public sealed class OnlineTrackSearchTermsDto
{
    /// <summary>
    /// The title that was searched for.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// The artist that was searched for, or <c>null</c> for a search without artist.
    /// </summary>
    public string? Artist { get; init; }

    /// <summary>
    /// The album that was searched for, or <c>null</c> for a search without album.
    /// </summary>
    public string? Album { get; init; }
}
