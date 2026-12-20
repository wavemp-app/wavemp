using AwesomeAssertions;
using WaveMP.Core.Cleanup.Categories;

namespace WaveMP.Core.Cleanup.Tests.Categories;

[TestFixture]
public class CleanupCategoriesTests
{
    [Test]
    public void IsPreselected_EveryCategory_SelectsAllButTheUnknownFiles()
    {
        CleanupCategories.All.Where(CleanupCategories.IsPreselected).Should().Equal(
            CleanupCategories.All.Where(category => category != CleanupCategory.UnknownFiles));
    }

    [Test]
    public void RemovalsOf_EveryCategory_TrashesMediaFilesDeletesDataFilesAndClearsTheCache()
    {
        CleanupCategories.RemovalsOf(CleanupCategory.UnusedPictures).Should().Equal(CleanupRemoval.Trash);
        CleanupCategories.RemovalsOf(CleanupCategory.UnknownFiles).Should().Equal(CleanupRemoval.Trash);
        CleanupCategories.RemovalsOf(CleanupCategory.Leftovers)
            .Should().Equal(CleanupRemoval.Trash, CleanupRemoval.Delete);
        CleanupCategories.RemovalsOf(CleanupCategory.ReplacedPictureCopies).Should().Equal(CleanupRemoval.Delete);
        CleanupCategories.RemovalsOf(CleanupCategory.EmptyFolders).Should().Equal(CleanupRemoval.Delete);
        CleanupCategories.RemovalsOf(CleanupCategory.Cache).Should().Equal(CleanupRemoval.Clear);
    }
}
