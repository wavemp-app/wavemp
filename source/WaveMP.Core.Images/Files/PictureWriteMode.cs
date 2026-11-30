namespace WaveMP.Core.Images.Files;

/// <summary>
/// How a picture is written next to the media files when there are pictures of the same name.
/// </summary>
public enum PictureWriteMode
{
    /// <summary>
    /// A picture of the same base name (any picture extension) leaves the folder unchanged; nothing is written. Used
    /// when WaveMP moves pictures of the data folder into the media folder: a file there is never replaced.
    /// </summary>
    KeepExisting,

    /// <summary>
    /// The new picture replaces the pictures of the same base name and of the competing base names. Each of them is
    /// first copied into the folder <c>replaced</c> of the data folder and checked there; only then it is removed from
    /// the media folder. Used when an admin sets a new picture.
    /// </summary>
    ReplaceExisting,
}
