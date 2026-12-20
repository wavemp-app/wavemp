namespace WaveMP.Core.Cleanup.Categories;

/// <summary>
/// What the clean-up knows about its categories: their order, which are selected by default and how their files go.
/// </summary>
public static class CleanupCategories
{
    /// <summary>
    /// All categories in the order of the clean-up.
    /// </summary>
    public static IReadOnlyList<CleanupCategory> All { get; } = Enum.GetValues<CleanupCategory>();

    /// <summary>
    /// The categories that read the media folders from the disk (one walk serves all of them).
    /// </summary>
    public static IReadOnlySet<CleanupCategory> MediaFolderWalk { get; } = new HashSet<CleanupCategory>
    {
        CleanupCategory.EmptyFolders,
        CleanupCategory.Leftovers,
        CleanupCategory.UnknownFiles,
    };

    /// <summary>
    /// Whether the category is selected by default: every category but the files unknown to WaveMP, which may be
    /// files of the admin such as a booklet.
    /// </summary>
    public static bool IsPreselected(CleanupCategory category)
    {
        return category != CleanupCategory.UnknownFiles;
    }

    /// <summary>
    /// How the files of the category go.
    /// </summary>
    public static IReadOnlyList<CleanupRemoval> RemovalsOf(CleanupCategory category)
    {
        return category switch
        {
            CleanupCategory.UnusedPictures or CleanupCategory.UnusedLyrics or CleanupCategory.UnknownFiles =>
                [CleanupRemoval.Trash],
            CleanupCategory.Leftovers => [CleanupRemoval.Trash, CleanupRemoval.Delete],
            CleanupCategory.Cache => [CleanupRemoval.Clear],
            _ => [CleanupRemoval.Delete],
        };
    }
}
