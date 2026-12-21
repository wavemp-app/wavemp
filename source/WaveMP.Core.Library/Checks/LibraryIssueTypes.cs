using WaveMP.Data.Entities;

namespace WaveMP.Core.Library.Checks;

/// <summary>
/// The kinds of problems of the library in the order the clients show them, and how much each matters.
/// </summary>
public static class LibraryIssueTypes
{
    /// <summary>
    /// All kinds: the problems first, then the hints.
    /// </summary>
    public static IReadOnlyList<LibraryIssueType> All { get; } =
    [
        LibraryIssueType.UnreadableFile,
        LibraryIssueType.OrganizeConflict,
        LibraryIssueType.MissingTags,
        LibraryIssueType.UnknownAlbum,
        LibraryIssueType.MissingCover,
        LibraryIssueType.PossibleDuplicate,
        LibraryIssueType.VideoWithoutAudio,
        LibraryIssueType.AudioWithoutVideo,
        LibraryIssueType.PossibleMultipleArtists,
    ];

    /// <summary>
    /// How much a kind of problem matters: videos without audio, songs without video and names that may name several
    /// artists are hints only.
    /// </summary>
    public static LibraryIssueSeverity SeverityOf(LibraryIssueType type)
    {
        return type is LibraryIssueType.VideoWithoutAudio
            or LibraryIssueType.AudioWithoutVideo
            or LibraryIssueType.PossibleMultipleArtists
            ? LibraryIssueSeverity.Hint
            : LibraryIssueSeverity.Problem;
    }

    /// <summary>
    /// How a problem can be fixed, in the order clients offer it. The metadata editor fixes missing tags, unknown
    /// albums, missing covers, possible duplicates and names of several artists; the online search finds tags, albums
    /// and covers; a name of several artists can be split or kept while a split is suggested. All of these write tags
    /// and need an audio file, the only files whose tags are written. The files of every track can be chosen; a
    /// problem without track (an unreadable file of no track) has no fix.
    /// A conflict of automatic organizing is solved on the organize page.
    /// </summary>
    /// <param name="type">The kind of problem.</param>
    /// <param name="hasTrack">Whether the problem belongs to a track.</param>
    /// <param name="hasAudio">Whether the track has an audio file.</param>
    /// <param name="hasSuggestedArtists">Whether a split of the artist name is suggested.</param>
    public static IReadOnlyList<LibraryIssueFix> FixesOf(
        LibraryIssueType type,
        bool hasTrack,
        bool hasAudio,
        bool hasSuggestedArtists = false)
    {
        if (!hasTrack)
        {
            return [];
        }

        List<LibraryIssueFix> fixes = [];
        if (type == LibraryIssueType.OrganizeConflict)
        {
            fixes.Add(LibraryIssueFix.OpenOrganize);
        }

        if (hasAudio && type is LibraryIssueType.MissingTags
            or LibraryIssueType.UnknownAlbum
            or LibraryIssueType.MissingCover
            or LibraryIssueType.PossibleDuplicate
            or LibraryIssueType.PossibleMultipleArtists)
        {
            fixes.Add(LibraryIssueFix.EditMetadata);
        }

        if (hasAudio && type is LibraryIssueType.MissingTags
            or LibraryIssueType.UnknownAlbum
            or LibraryIssueType.MissingCover)
        {
            fixes.Add(LibraryIssueFix.SearchOnline);
        }

        if (hasAudio && hasSuggestedArtists && type == LibraryIssueType.PossibleMultipleArtists)
        {
            fixes.Add(LibraryIssueFix.SplitArtists);
        }

        fixes.Add(LibraryIssueFix.ShowFiles);
        return fixes;
    }

    /// <summary>
    /// The kinds of a severity, in the order of <see cref="All"/>.
    /// </summary>
    public static IReadOnlyList<LibraryIssueType> OfSeverity(LibraryIssueSeverity severity)
    {
        return [.. All.Where(type => SeverityOf(type) == severity)];
    }
}
