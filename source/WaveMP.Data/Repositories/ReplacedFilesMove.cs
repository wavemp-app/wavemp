namespace WaveMP.Data.Repositories;

/// <summary>
/// A move of files in the media folder that the kept copies of replaced pictures (<c>replaced_pictures</c>) and
/// lyrics (<c>replaced_lyrics_files</c>) follow, so they are listed and restorable at the new place. The entries keep
/// the place of the replaced file as source, folder and file name; a move changes the place of the entries it concerns
/// and keeps their extension. Base names are compared without regard to case, as the lists of replaced files do.
/// <list type="bullet">
/// <item>A song (<see cref="ForSong"/>): the entries in its old folder with its old base name, e.g. <c>Song.lrc</c>
/// and <c>Song.png</c>, get its new folder and base name.</item>
/// <item>A folder (<see cref="ForFolder"/>), whose songs and other files all moved into one new folder: the entries in
/// its old folder whose base name no file of the library in the old folder has any more, e.g. the earlier covers of
/// its album, get the new folder and keep their name. Entries of songs that stayed in the old folder stay.</item>
/// </list>
/// </summary>
/// <param name="FromSourceId">The media source of the old place.</param>
/// <param name="FromDirectoryPath">The old folder relative to the folder of its source.</param>
/// <param name="FromBaseName">The old base name of the song; <c>null</c> for a folder.</param>
/// <param name="ToSourceId">The media source of the new place.</param>
/// <param name="ToDirectoryPath">The new folder relative to the folder of its source.</param>
/// <param name="ToBaseName">The new base name of the song; <c>null</c> for a folder.</param>
public sealed record ReplacedFilesMove(
    Guid FromSourceId,
    string FromDirectoryPath,
    string? FromBaseName,
    Guid ToSourceId,
    string ToDirectoryPath,
    string? ToBaseName)
{
    /// <summary>
    /// Whether the move is one of a folder rather than of a song.
    /// </summary>
    public bool IsFolder => FromBaseName is null;

    /// <summary>
    /// Whether the place changes at all.
    /// </summary>
    public bool ChangesPlace => FromSourceId != ToSourceId
        || !string.Equals(FromDirectoryPath, ToDirectoryPath, StringComparison.Ordinal)
        || !string.Equals(FromBaseName, ToBaseName, StringComparison.Ordinal);

    /// <summary>
    /// The move of a song from one folder and base name to another.
    /// </summary>
    public static ReplacedFilesMove ForSong(
        Guid fromSourceId,
        string fromDirectoryPath,
        string fromBaseName,
        Guid toSourceId,
        string toDirectoryPath,
        string toBaseName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fromBaseName);
        ArgumentException.ThrowIfNullOrEmpty(toBaseName);
        return new ReplacedFilesMove(
            fromSourceId,
            fromDirectoryPath,
            fromBaseName,
            toSourceId,
            toDirectoryPath,
            toBaseName);
    }

    /// <summary>
    /// The move of the files of a folder into another folder.
    /// </summary>
    public static ReplacedFilesMove ForFolder(
        Guid fromSourceId,
        string fromDirectoryPath,
        Guid toSourceId,
        string toDirectoryPath)
    {
        return new ReplacedFilesMove(fromSourceId, fromDirectoryPath, null, toSourceId, toDirectoryPath, null);
    }
}
