namespace WaveMP.Data.Entities;

/// <summary>
/// What an organize operation does. Stored as its name.
/// </summary>
public enum OrganizeOperationKind
{
    /// <summary>
    /// Applies an own album: writes its tags and moves its songs by the layout template.
    /// </summary>
    OwnAlbum,

    /// <summary>
    /// Moves the songs of the library (or of one media source) by the layout template; writes no tags.
    /// </summary>
    Library,

    /// <summary>
    /// Undoes an earlier operation.
    /// </summary>
    Undo,

    /// <summary>
    /// Moves songs of the queue of automatic organizing by the layout template, without a preview, after a change made
    /// in WaveMP; writes no tags. Can be undone like the other operations.
    /// </summary>
    Automatic,
}
