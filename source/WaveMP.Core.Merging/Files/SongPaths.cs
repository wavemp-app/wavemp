namespace WaveMP.Core.Merging.Files;

/// <summary>
/// Paths of the files of a song relative to the folder of their source, with <c>/</c>. Pure.
/// </summary>
internal static class SongPaths
{
    /// <summary>
    /// The extension of a file name as it is written, without the dot; empty without one.
    /// </summary>
    public static string ExtensionOf(string fileName)
    {
        int dot = fileName.LastIndexOf('.');
        return dot <= 0 ? string.Empty : fileName[(dot + 1)..];
    }

    /// <summary>
    /// The name a file of a song gets in a folder with a base name: the base name with its own extension.
    /// </summary>
    public static string PathOf(string directoryPath, string baseName, string fileName)
    {
        string extension = ExtensionOf(fileName);
        string name = extension.Length == 0 ? baseName : baseName + "." + extension;
        return directoryPath.Length == 0 ? name : directoryPath + "/" + name;
    }

    /// <summary>
    /// The base name of a file name: without its extension.
    /// </summary>
    public static string BaseNameOf(string fileName)
    {
        int dot = fileName.LastIndexOf('.');
        return dot <= 0 ? fileName : fileName[..dot];
    }
}
