using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.Images.Options;

/// <summary>
/// Settings of the pictures of the library that WaveMP writes next to the media files, from the section
/// <see cref="SectionName"/>. The folder <see cref="FolderName"/> of the data folder keeps a copy of every picture of
/// the media folder that a new picture replaced (<c>replaced</c>) and the unfinished conversions (<c>.tmp</c>).
/// </summary>
public sealed class LibraryImageOptions
{
    public const string SectionName = "LibraryImages";
    public const string FolderName = "library-images";
    public const string ReplacedFolderName = "replaced";
    public const string TemporaryFolderName = ".tmp";

    /// <summary>
    /// Absolute path of the folder, set from the data folder.
    /// </summary>
    public string RootPath { get; set; } = DataPaths.DefaultDataPath + "/" + FolderName;

    /// <summary>
    /// Largest picture an admin may upload as cover of an album or a song, in bytes (10 MiB).
    /// </summary>
    public long MaxUploadBytes { get; set; } = 10L * 1024 * 1024;

    /// <summary>
    /// Largest width and height in pixels of a picture written next to the media files; larger pictures are scaled
    /// down, smaller ones are never enlarged. As large as the largest size of the covers the clients ask for.
    /// </summary>
    public int MaxSize { get; set; } = 2000;

    public string ReplacedPath => Path.Combine(RootPath, ReplacedFolderName);

    public string TemporaryPath => Path.Combine(RootPath, TemporaryFolderName);
}
