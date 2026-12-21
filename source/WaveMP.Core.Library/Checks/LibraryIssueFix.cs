namespace WaveMP.Core.Library.Checks;

/// <summary>
/// A way to fix a problem of the library that clients offer next to it.
/// </summary>
public enum LibraryIssueFix
{
    /// <summary>
    /// Edit the tags of the track in the metadata editor.
    /// </summary>
    EditMetadata,

    /// <summary>
    /// Search the tags and the cover of the track online.
    /// </summary>
    SearchOnline,

    /// <summary>
    /// Answer whether the artist name of the track stands for several artists (split or keep).
    /// </summary>
    SplitArtists,

    /// <summary>
    /// Choose the files of the track.
    /// </summary>
    ShowFiles,

    /// <summary>
    /// Move the files of the track on the organize page, after a preview.
    /// </summary>
    OpenOrganize,
}
