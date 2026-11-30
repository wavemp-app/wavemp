namespace WaveMP.Core.Images.Files;

/// <summary>
/// Where a picture goes in the media folder.
/// </summary>
/// <param name="SourceId">Id of the media source.</param>
/// <param name="DirectoryPath">The folder relative to the folder of the source, separated by <c>/</c>; empty for the
/// folder of the source itself.</param>
/// <param name="BaseName">The name of the picture without extension, e.g. <c>cover</c>.</param>
/// <param name="Extension">The extension without dot, e.g. <c>jpg</c>.</param>
/// <param name="CompetingBaseNames">Further base names whose pictures would hide the new one, e.g. the picture named
/// after the album when <c>cover.jpg</c> is written. They are moved aside like the pictures with the same base name
/// when a picture replaces the earlier ones; otherwise they are left alone.</param>
public sealed record PictureTarget(
    Guid SourceId,
    string DirectoryPath,
    string BaseName,
    string Extension,
    IReadOnlyList<string>? CompetingBaseNames = null)
{
    public string FileName => BaseName + "." + Extension;

    public string RelativePath => RelativePathOf(FileName);

    /// <summary>
    /// The path of a file of the folder relative to the folder of the source.
    /// </summary>
    public string RelativePathOf(string fileName)
    {
        return DirectoryPath.Length == 0 ? fileName : DirectoryPath + "/" + fileName;
    }
}
