namespace WaveMP.Data.Entities;

/// <summary>
/// The kind of a problem the library check found. Stored as its name.
/// </summary>
public enum LibraryIssueType
{
    /// <summary>
    /// The track has no cover: neither its own nor one of its album, also no online cover.
    /// </summary>
    MissingCover,

    /// <summary>
    /// The tags of the file of the track lack the title, the artist or the album (see
    /// <see cref="LibraryIssue.MissingTags"/>).
    /// </summary>
    MissingTags,

    /// <summary>
    /// The track has no album, so the clients show it under "Unknown album".
    /// </summary>
    UnknownAlbum,

    /// <summary>
    /// Another track has the same artist and title and a similar duration (see
    /// <see cref="LibraryIssue.RelatedTrackId"/>).
    /// </summary>
    PossibleDuplicate,

    /// <summary>
    /// A file cannot be read completely: it is damaged, ffprobe cannot read it, not a single frame of it can be
    /// decoded, its tags cannot be read or it is copy-protected (see <see cref="LibraryIssue.FileIssue"/>).
    /// </summary>
    UnreadableFile,

    /// <summary>
    /// The track has a video but no audio file. A hint only.
    /// </summary>
    VideoWithoutAudio,

    /// <summary>
    /// The track has an audio file but no video. A hint only.
    /// </summary>
    AudioWithoutVideo,

    /// <summary>
    /// An artist name of the track may name several artists: it contains a comma, a slash, or "&amp;", "and", "x" or
    /// "+" between spaces (e.g. "Simon &amp; Garfunkel" or "Bob Sinclar &amp; K.Flay"), which the scan never splits,
    /// and the tags do not hold the artists as separate values. A hint only; the admin confirms the suggested split or
    /// keeps the name, both by writing the artists as separate values.
    /// </summary>
    PossibleMultipleArtists,

    /// <summary>
    /// Automatic organizing could not move the files of the track to the place of the layout template (see
    /// <see cref="LibraryIssue.OrganizeConflict"/>), e.g. because another file has the new name already; the track
    /// stays where it is. Recorded by the queue of automatic organizing, not by the check.
    /// </summary>
    OrganizeConflict,
}
