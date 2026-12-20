namespace WaveMP.Core.Images.Covers;

/// <summary>
/// What a song shows as its cover.
/// </summary>
public enum TrackShownCover
{
    /// <summary>
    /// Nothing: clients show their placeholder.
    /// </summary>
    None,

    /// <summary>
    /// The picture of its album.
    /// </summary>
    Album,

    /// <summary>
    /// Its own cover, because its album has no picture or it has no album.
    /// </summary>
    Own,
}

/// <summary>
/// Where the own cover of a song comes from.
/// </summary>
public enum TrackOwnCoverKind
{
    /// <summary>
    /// The song has no cover of its own.
    /// </summary>
    None,

    /// <summary>
    /// Its picture file with the base name of the song (<c>Song.jpg</c>).
    /// </summary>
    File,

    /// <summary>
    /// Its picture kept in the data folder, because the media folder could not be written.
    /// </summary>
    DataFolder,

    /// <summary>
    /// The picture embedded in its audio or video file; it is only read, never written or removed.
    /// </summary>
    Embedded,
}

/// <summary>
/// The cover of a song following the fixed rule: the picture of its album, otherwise its own cover.
/// </summary>
/// <param name="Shown">What the song shows.</param>
/// <param name="Own">Where its own cover comes from, also while the picture of its album hides it.</param>
/// <param name="AlbumHasPicture">Whether its album has a picture.</param>
public sealed record TrackCoverState(TrackShownCover Shown, TrackOwnCoverKind Own, bool AlbumHasPicture);
