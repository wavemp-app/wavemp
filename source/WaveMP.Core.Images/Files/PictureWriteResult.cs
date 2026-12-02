namespace WaveMP.Core.Images.Files;

/// <summary>
/// The outcome of writing a picture next to the media files.
/// </summary>
/// <param name="Status">What happened.</param>
/// <param name="ChangedPaths">The paths relative to the folder of the source that changed (the new picture first,
/// then the pictures it replaced), to read the folder again; empty if nothing changed.</param>
public sealed record PictureWriteResult(PictureWriteStatus Status, IReadOnlyList<string> ChangedPaths)
{
    public static PictureWriteResult NameTaken { get; } = new(PictureWriteStatus.NameTaken, []);

    public static PictureWriteResult Unavailable { get; } = new(PictureWriteStatus.Unavailable, []);

    public static PictureWriteResult AlreadyThere { get; } = new(PictureWriteStatus.AlreadyThere, []);

    public static PictureWriteResult BackupFailed { get; } = new(PictureWriteStatus.BackupFailed, []);

    /// <summary>
    /// Whether the picture lies in the folder now, written now or before.
    /// </summary>
    public bool IsInPlace => Status is PictureWriteStatus.Written or PictureWriteStatus.AlreadyThere;
}

/// <summary>
/// What happened when a picture was written next to the media files.
/// </summary>
public enum PictureWriteStatus
{
    /// <summary>
    /// The picture was written and read back unchanged.
    /// </summary>
    Written,

    /// <summary>
    /// The folder holds the same picture under the name already, e.g. from a run that was interrupted.
    /// </summary>
    AlreadyThere,

    /// <summary>
    /// A picture of the same base name exists and was kept (<see cref="IMediaFolderPictures.AddAsync"/>).
    /// </summary>
    NameTaken,

    /// <summary>
    /// The folder is missing or cannot be written (e.g. mounted read-only); nothing was changed.
    /// </summary>
    Unavailable,

    /// <summary>
    /// A picture to replace could not be copied into the data folder or the copy differs from it; nothing was changed
    /// (<see cref="IMediaFolderPictures.ReplaceAsync"/>).
    /// </summary>
    BackupFailed,
}
