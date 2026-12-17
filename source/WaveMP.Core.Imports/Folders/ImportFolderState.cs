namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// Whether the import folder takes files.
/// </summary>
public enum ImportFolderState
{
    /// <summary>
    /// The admin switched the import folder off.
    /// </summary>
    Disabled,

    /// <summary>
    /// The folder does not exist in the container: nothing is mounted at <c>IMPORT_PATH</c>.
    /// </summary>
    Missing,

    /// <summary>
    /// The folder cannot be written, so files can neither be moved out of it nor into <c>_failed</c>.
    /// </summary>
    NotWritable,

    /// <summary>
    /// New files are taken.
    /// </summary>
    Watching,
}
