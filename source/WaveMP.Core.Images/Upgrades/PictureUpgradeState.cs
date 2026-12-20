namespace WaveMP.Core.Images.Upgrades;

/// <summary>
/// Which parts of the upgrade to the fixed names of the pictures are done; kept as group
/// <see cref="Key"/> of the settings store, so each part runs exactly once.
/// </summary>
public sealed class PictureUpgradeState
{
    public const string Key = "pictureUpgrade";

    /// <summary>
    /// The albums got their one picture file.
    /// </summary>
    public bool AlbumsDone { get; set; }

    /// <summary>
    /// The artists got their one picture file.
    /// </summary>
    public bool ArtistsDone { get; set; }
}
