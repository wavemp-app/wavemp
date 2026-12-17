namespace WaveMP.Data.Repositories;

/// <summary>
/// Sort keys of the files in the trash.
/// </summary>
public enum TrashedFileSortField
{
    /// <summary>
    /// When the file was moved into the trash.
    /// </summary>
    TrashedAt,

    /// <summary>
    /// The original path of the file.
    /// </summary>
    Path,

    /// <summary>
    /// The size of the file.
    /// </summary>
    Size,
}
