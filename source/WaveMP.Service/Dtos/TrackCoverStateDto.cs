namespace WaveMP.Service.Dtos;

/// <summary>
/// The cover of a song following the fixed rule: the picture of its album, otherwise its own cover (its picture file
/// <c>Song.jpg</c>, otherwise the picture embedded in its file), otherwise none.
/// </summary>
public sealed class TrackCoverStateDto
{
    /// <summary>
    /// What the song shows.
    /// </summary>
    public required TrackShownCoverDto Shown { get; init; }

    /// <summary>
    /// Where its own cover comes from (GetTrackOwnCover), also while the picture of its album hides it.
    /// </summary>
    public required TrackOwnCoverKindDto Own { get; init; }

    /// <summary>
    /// Whether its album has a picture; the song shows it instead of its own cover.
    /// </summary>
    public required bool AlbumHasPicture { get; init; }
}
