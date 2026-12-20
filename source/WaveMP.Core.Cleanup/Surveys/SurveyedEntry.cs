namespace WaveMP.Core.Cleanup.Surveys;

/// <summary>
/// A file or folder that a survey of a media folder found.
/// </summary>
/// <param name="RelativePath">Path relative to the media folder, separated by <c>/</c>.</param>
/// <param name="Size">Size in bytes; 0 for a folder.</param>
/// <param name="ModifiedAt">Time of the last change.</param>
internal sealed record SurveyedEntry(string RelativePath, long Size, DateTimeOffset ModifiedAt);

/// <summary>
/// What a survey of a media folder found, each list ordered by path.
/// </summary>
/// <param name="UnknownFiles">Files the library does not use by their extension.</param>
/// <param name="EmptyFolders">Folders without any file in them or their subfolders, the deepest first where one lies
/// in another.</param>
/// <param name="Leftovers">Unfinished files of WaveMP older than the limit.</param>
internal sealed record MediaFolderFindings(
    IReadOnlyList<SurveyedEntry> UnknownFiles,
    IReadOnlyList<SurveyedEntry> EmptyFolders,
    IReadOnlyList<SurveyedEntry> Leftovers);
