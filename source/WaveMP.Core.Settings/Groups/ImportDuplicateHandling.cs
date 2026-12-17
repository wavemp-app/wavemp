namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// What the import folder does with a file whose song is already in the library: a song with the same artist and
/// title and a similar duration that already has a file of the same kind (audio or video). Stored as its name.
/// </summary>
public enum ImportDuplicateHandling
{
    /// <summary>
    /// Imports the file anyway and marks it as a possible duplicate; the review decides.
    /// </summary>
    Review,

    /// <summary>
    /// Does not import the file: it goes into the folder <c>_failed</c> of the import folder with the reason.
    /// </summary>
    Skip,
}
