using System.Globalization;
using System.Text.RegularExpressions;

namespace WaveMP.Core.Trash.Files;

/// <summary>
/// The trash folder of a media source and the names in it. The folder lies in the folder of the source and starts with
/// a dot, so the scan, the file watcher and the organizer skip it like every hidden name. Every move into the trash
/// gets a folder of its own, named by the time of the move (UTC) and a random part, e.g.
/// <c>20261216T101500Z-3f2a9c1b</c>; below it the files keep their original relative paths.
/// </summary>
public static partial class TrashFolder
{
    /// <summary>
    /// Name of the trash folder in the folder of a media source.
    /// </summary>
    public const string Name = ".wavemp-trash";

    private const string TimeFormat = "yyyyMMdd'T'HHmmss'Z'";

    /// <summary>
    /// The absolute path of the trash folder of a media source.
    /// </summary>
    public static string PathIn(string rootPath)
    {
        return Path.Combine(rootPath, Name);
    }

    /// <summary>
    /// A new name for the folder of a move into the trash.
    /// </summary>
    public static string NewMoveName(DateTimeOffset now)
    {
        string time = now.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture);
        return $"{time}-{Guid.NewGuid():N}"[..(time.Length + 9)];
    }

    /// <summary>
    /// The time a folder of a move into the trash names, or <c>null</c> if the name is not one of WaveMP.
    /// </summary>
    public static DateTimeOffset? TimeOfMove(string moveName)
    {
        Match match = MoveNamePattern().Match(moveName);
        return match.Success && DateTime.TryParseExact(
                match.Groups["time"].Value,
                TimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out DateTime time)
            ? new DateTimeOffset(time, TimeSpan.Zero)
            : null;
    }

    /// <summary>
    /// The path of a file relative to the trash folder: the folder of the move and the original path.
    /// </summary>
    public static string TrashPathOf(string moveName, string originalPath)
    {
        return moveName + "/" + originalPath;
    }

    /// <summary>
    /// The folder of the move of a path relative to the trash folder (its first folder), or <c>null</c> for a file
    /// right in the trash folder.
    /// </summary>
    public static string? MoveNameOf(string trashPath)
    {
        int separator = trashPath.IndexOf('/', StringComparison.Ordinal);
        return separator < 0 ? null : trashPath[..separator];
    }

    /// <summary>
    /// The original path of a path relative to the trash folder: the path below the folder of the move; for a file
    /// right in the trash folder its name.
    /// </summary>
    public static string OriginalPathOf(string trashPath)
    {
        int separator = trashPath.IndexOf('/', StringComparison.Ordinal);
        return separator < 0 ? trashPath : trashPath[(separator + 1)..];
    }

    /// <summary>
    /// Whether a path relative to the folder of a source is the trash folder or lies in it.
    /// </summary>
    public static bool IsInside(string relativePath)
    {
        return string.Equals(relativePath, Name, StringComparison.OrdinalIgnoreCase)
            || relativePath.StartsWith(Name + "/", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex("^(?<time>[0-9]{8}T[0-9]{6}Z)-[0-9a-f]{8}$", RegexOptions.CultureInvariant)]
    private static partial Regex MoveNamePattern();
}
