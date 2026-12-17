namespace WaveMP.Data.Entities;

/// <summary>
/// Why a file of the media folder was moved into the trash. Stored as its name.
/// </summary>
public enum TrashReason
{
    /// <summary>
    /// An admin deleted the file or its song.
    /// </summary>
    Deleted,

    /// <summary>
    /// The file was left over when songs or albums were merged.
    /// </summary>
    Merged,

    /// <summary>
    /// A clean-up of the library removed the file.
    /// </summary>
    CleanedUp,

    /// <summary>
    /// A new file took its place, e.g. a new cover.
    /// </summary>
    Replaced,

    /// <summary>
    /// The file was found in the trash folder without an entry of its own (e.g. after the database was restored from
    /// an older backup).
    /// </summary>
    Unknown,
}
