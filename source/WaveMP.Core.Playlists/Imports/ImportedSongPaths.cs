using WaveMP.Data.Projections;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Finds the songs of the library by the paths an imported playlist names: a path of another computer or player
/// (absolute, relative, a <c>file://</c> address) agrees with a file of the library if it ends with the path of the
/// file relative to its media source, or at least with its folder and file name, without regard to case. A file name
/// alone counts only if exactly one file of the library has it.
/// </summary>
internal static class ImportedSongPaths
{
    /// <summary>
    /// The path with <c>/</c> as separator, without the <c>file://</c> scheme and with its escapes decoded.
    /// </summary>
    public static string Normalize(string path)
    {
        string text = path.Trim();
        if (text.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            text = Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) ? uri.LocalPath : text[5..];
        }
        else if (text.Contains('%', StringComparison.Ordinal))
        {
            text = Uri.UnescapeDataString(text);
        }

        return text.Replace('\\', '/');
    }

    /// <summary>
    /// The file name of the path in lower case; <c>null</c> for an address of the web or a path without name.
    /// </summary>
    public static string? FileNameOf(string path)
    {
        if (path.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string normalized = Normalize(path);
        string name = normalized[(normalized.LastIndexOf('/') + 1)..];
        return name.Length == 0 ? null : name.ToLowerInvariant();
    }

    /// <summary>
    /// The track whose file the path names, or <c>null</c>: the file whose relative path is the longest end of the
    /// path, with at least its folder; the file alone if exactly one file has the name.
    /// </summary>
    public static Guid? Find(string path, IReadOnlyList<LibraryFileRow> files)
    {
        string normalized = "/" + Normalize(path).ToLowerInvariant();
        LibraryFileRow? best = null;
        int bestLength = 0;
        foreach (LibraryFileRow file in files)
        {
            string relative = "/" + file.RelativePath.ToLowerInvariant();
            if (relative.Contains('/', StringComparison.Ordinal)
                && relative.LastIndexOf('/') > 0
                && normalized.EndsWith(relative, StringComparison.Ordinal)
                && relative.Length > bestLength)
            {
                best = file;
                bestLength = relative.Length;
            }
        }

        if (best is not null)
        {
            return best.TrackId;
        }

        string? name = FileNameOf(path);
        if (name is null)
        {
            return null;
        }

        List<LibraryFileRow> sameName = [.. files.Where(file =>
            file.RelativePath[(file.RelativePath.LastIndexOf('/') + 1)..]
                .Equals(name, StringComparison.OrdinalIgnoreCase))];
        if (sameName.Count == 0)
        {
            return null;
        }

        // A folder and file name of the path that agree with the end of a relative path of a file in a subfolder.
        string[] parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
        {
            string end = "/" + parts[^2] + "/" + parts[^1];
            List<LibraryFileRow> inFolder = [.. sameName.Where(file =>
                ("/" + file.RelativePath.ToLowerInvariant()).EndsWith(end, StringComparison.Ordinal))];
            if (inFolder.Select(file => file.TrackId).Distinct().Count() == 1)
            {
                return inFolder[0].TrackId;
            }
        }

        return sameName.Select(file => file.TrackId).Distinct().Count() == 1 ? sameName[0].TrackId : null;
    }
}
