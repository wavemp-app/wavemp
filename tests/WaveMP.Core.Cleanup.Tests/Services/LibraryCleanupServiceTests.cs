using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Caching.Services;
using WaveMP.Core.Caching.Stores;
using WaveMP.Core.Cleanup.Categories;
using WaveMP.Core.Cleanup.Options;
using WaveMP.Core.Cleanup.Plans;
using WaveMP.Core.Cleanup.Services;
using WaveMP.Core.Cleanup.Tests.Fakes;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Cleanup.Tests.Services;

/// <summary>
/// The clean-up of a test library: the overview of the categories, their pages, and the removal of the selected
/// categories, whose files of the media folder go into the trash while the data folder is deleted and the cache is
/// cleared.
/// </summary>
[TestFixture]
public class LibraryCleanupServiceTests
{
    private CleanupWorld _world = null!;
    private FolderTrash _trash = null!;
    private ICacheService _cacheService = null!;
    private ILibraryScanner _scanner = null!;
    private LibraryMaintenanceLock _maintenanceLock = null!;
    private LibraryWriteLock _writeLock = null!;
    private CleanupPlanCache _planCache = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new CleanupWorld();
        _trash = new FolderTrash(_world.Media.Path);
        _cacheService = Substitute.For<ICacheService>();
        _scanner = Substitute.For<ILibraryScanner>();
        _maintenanceLock = new LibraryMaintenanceLock();
        _writeLock = new LibraryWriteLock();
        _planCache = new CleanupPlanCache();
        _world.Cache.GetUsage().Returns(Usage(0, 0));
    }

    [TearDown]
    public void TearDown()
    {
        _maintenanceLock.Dispose();
        _writeLock.Dispose();
        _world.Dispose();
    }

    [Test]
    public async Task PreviewAsync_Files_CountsEveryCategoryAndSelectsAllButTheUnknownFiles()
    {
        _world.AddUnusedPicture("Band/Album/folder.jpg", 4);
        _world.AddUnusedPicture("Band/Album/front.jpg", 6);
        _world.Media.Write("Band/Album/booklet.pdf", 3);
        _world.Media.CreateDirectory("Empty");

        CleanupOverview overview = await CreateService().PreviewAsync();

        overview.Categories.Select(category => category.Category).Should().Equal(CleanupCategories.All);
        overview.Categories.Single(category => category.Category == CleanupCategory.UnusedPictures)
            .Should().Match<CleanupCategorySummary>(category => category.FileCount == 2 && category.TotalSize == 10
                && category.IsPreselected);
        overview.Categories.Single(category => category.Category == CleanupCategory.UnknownFiles)
            .Should().Match<CleanupCategorySummary>(category => category.FileCount == 1 && !category.IsPreselected
                && category.Removals.SequenceEqual(new[] { CleanupRemoval.Trash }));
        overview.Categories.Single(category => category.Category == CleanupCategory.EmptyFolders)
            .FileCount.Should().Be(1);
        (overview.FileCount, overview.TotalSize).Should().Be((4, 13L));
        File.Exists(_world.Media.Combine("Band/Album/folder.jpg")).Should().BeTrue();
    }

    [Test]
    public async Task ListAsync_AfterThePreview_PagesItsFilesWithoutLookingAgain()
    {
        _world.AddUnusedPicture("A/1.jpg");
        _world.AddUnusedPicture("A/2.jpg");
        _world.AddUnusedPicture("A/3.jpg");
        LibraryCleanupService service = CreateService();
        await service.PreviewAsync();

        Page<CleanupItem> page = await service.ListAsync(CleanupCategory.UnusedPictures, 1, 1);

        page.Items.Select(item => item.Path).Should().Equal("A/2.jpg");
        (page.Offset, page.Limit, page.Total).Should().Be((1, 1, 3));
        await _world.Pictures.Received(1).GetAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ListAsync_WithoutAPreview_LooksAtTheFolders()
    {
        _world.AddLyricsWithoutTrack("Song.lrc");

        Page<CleanupItem> page = await CreateService().ListAsync(CleanupCategory.UnusedLyrics, 0, 50);

        page.Items.Should().ContainSingle().Which.Path.Should().Be("Song.lrc");
    }

    [Test]
    public async Task RemoveAsync_UnusedPicturesAndLyrics_MovesThemIntoTheTrashAndReadsTheirFoldersAgain()
    {
        _world.AddUnusedPicture("Band/Album/folder.jpg", 4);
        _world.AddLyricsWithoutTrack("Band/Old.lrc", 2);

        CleanupRemovalResult result = await CreateService().RemoveAsync(
            [CleanupCategory.UnusedPictures, CleanupCategory.UnusedLyrics]);

        result.Status.Should().Be(CleanupRemovalStatus.Done);
        result.Categories.Should().Equal(
            new CleanupCategoryResult(CleanupCategory.UnusedPictures, 1, 4, 0),
            new CleanupCategoryResult(CleanupCategory.UnusedLyrics, 1, 2, 0));
        File.Exists(_world.Media.Combine("Band/Album/folder.jpg")).Should().BeFalse();
        _trash.Files.Select(file => (file.OriginalPath, file.Reason)).Should().BeEquivalentTo([
            ("Band/Album/folder.jpg", TrashReason.CleanedUp),
            ("Band/Old.lrc", TrashReason.CleanedUp),
        ]);
        await _scanner.Received(1).RefreshFoldersAsync(
            Arg.Is<IReadOnlyCollection<FolderRefresh>>(folders => folders
                .Select(folder => folder.DirectoryPath)
                .Order()
                .SequenceEqual(new[] { "Band", "Band/Album" })),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RemoveAsync_OnlySelectedCategories_LeavesTheOthersAlone()
    {
        _world.AddUnusedPicture("Band/folder.jpg");
        _world.Media.Write("Band/booklet.pdf");

        CleanupRemovalResult result = await CreateService().RemoveAsync([CleanupCategory.UnknownFiles]);

        result.Categories.Should().Equal(new CleanupCategoryResult(CleanupCategory.UnknownFiles, 1, 1, 0));
        File.Exists(_world.Media.Combine("Band/booklet.pdf")).Should().BeFalse();
        File.Exists(_world.Media.Combine("Band/folder.jpg")).Should().BeTrue();
        await _scanner.DidNotReceiveWithAnyArgs().RefreshFoldersAsync(default!, default);
    }

    [Test]
    public async Task RemoveAsync_BatchCannotBeMoved_MovesTheFilesOneByOneAndCountsTheRest()
    {
        _world.Media.Write("A/one.pdf");
        _world.Media.Write("A/two.pdf");
        IMediaFileTrash trash = Substitute.For<IMediaFileTrash>();
        trash.MoveAsync(
                Arg.Any<Guid>(),
                Arg.Is<IReadOnlyList<string>>(paths => paths.Count > 1),
                Arg.Any<TrashReason>(),
                Arg.Any<CancellationToken>())
            .Returns(TrashMoveResult.Failure(TrashMoveStatus.Failed));
        trash.MoveAsync(
                Arg.Any<Guid>(),
                Arg.Is<IReadOnlyList<string>>(paths => paths.Count == 1 && paths[0] == "A/one.pdf"),
                Arg.Any<TrashReason>(),
                Arg.Any<CancellationToken>())
            .Returns(new TrashMoveResult(TrashMoveStatus.Moved, []));
        trash.MoveAsync(
                Arg.Any<Guid>(),
                Arg.Is<IReadOnlyList<string>>(paths => paths.Count == 1 && paths[0] == "A/two.pdf"),
                Arg.Any<TrashReason>(),
                Arg.Any<CancellationToken>())
            .Returns(TrashMoveResult.Failure(TrashMoveStatus.Failed));

        CleanupRemovalResult result = await CreateService(trash).RemoveAsync([CleanupCategory.UnknownFiles]);

        result.Categories.Should().Equal(new CleanupCategoryResult(CleanupCategory.UnknownFiles, 1, 1, 1));
    }

    [Test]
    public async Task RemoveAsync_EmptyFolders_RemovesThemAndKeepsAFolderThatIsNoLongerEmpty()
    {
        _world.Media.CreateDirectory("Band/Old/CD1");
        _world.Media.Write("Band/Album/Song.flac");

        CleanupRemovalResult result = await CreateService().RemoveAsync([CleanupCategory.EmptyFolders]);

        result.Categories.Should().Equal(new CleanupCategoryResult(CleanupCategory.EmptyFolders, 2, 0, 0));
        Directory.Exists(_world.Media.Combine("Band/Old")).Should().BeFalse();
        Directory.Exists(_world.Media.Combine("Band/Album")).Should().BeTrue();
        _trash.Files.Should().BeEmpty();
    }

    [Test]
    public async Task RemoveAsync_ReplacedCopies_DeletesTheCopiesTheirFoldersAndTheirEntries()
    {
        var pictureEntry = Guid.NewGuid();
        var lyricsEntry = Guid.NewGuid();
        _world.Data.Write("library-images/replaced/20261202T101500-a/cover.png", 30);
        _world.Data.Write("library-images/replaced/20261203T101500-b/stray.jpg", 5);
        _world.Data.Write("lyrics/replaced/20261207T101500-c/Song.lrc", 8);
        _world.PictureCopies.Add(new ReplacedCopyRow(pictureEntry, "20261202T101500-a/cover.png"));
        _world.LyricsCopies.Add(new ReplacedCopyRow(lyricsEntry, "20261207T101500-c/Song.lrc"));

        CleanupRemovalResult result = await CreateService().RemoveAsync(
            [CleanupCategory.ReplacedLyricsCopies, CleanupCategory.ReplacedPictureCopies]);

        result.Categories.Should().Equal(
            new CleanupCategoryResult(CleanupCategory.ReplacedPictureCopies, 2, 35, 0),
            new CleanupCategoryResult(CleanupCategory.ReplacedLyricsCopies, 1, 8, 0));
        Directory.EnumerateFileSystemEntries(_world.Data.Combine("library-images/replaced")).Should().BeEmpty();
        Directory.EnumerateFileSystemEntries(_world.Data.Combine("lyrics/replaced")).Should().BeEmpty();
        await _world.Repository.Received(1).RemoveReplacedPicturesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { pictureEntry })),
            Arg.Any<CancellationToken>());
        await _world.Repository.Received(1).RemoveReplacedLyricsFilesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { lyricsEntry })),
            Arg.Any<CancellationToken>());
        _trash.Files.Should().BeEmpty();
    }

    [Test]
    public async Task RemoveAsync_CopyGoneMeanwhile_CountsItNeitherWayAndRemovesItsEntry()
    {
        var entry = Guid.NewGuid();
        CleanupItem gone = new(
            CleanupCategory.ReplacedLyricsCopies,
            CleanupRemoval.Delete,
            null,
            null,
            "lyrics/replaced/20261207T101500-c/Song.lrc",
            8,
            DateTimeOffset.UtcNow)
        {
            FullPath = _world.Data.Combine("lyrics/replaced/20261207T101500-c/Song.lrc"),
            EntryId = entry,
        };
        StaticPlanner planner = new(CleanupCategory.ReplacedLyricsCopies, gone);

        CleanupRemovalResult result = await CreateService(planner: planner)
            .RemoveAsync([CleanupCategory.ReplacedLyricsCopies]);

        result.Categories.Should().Equal(new CleanupCategoryResult(CleanupCategory.ReplacedLyricsCopies, 0, 0, 0));
        await _world.Repository.Received(1).RemoveReplacedLyricsFilesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { entry })),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RemoveAsync_OnlineCoversAndLeftovers_DeletesTheDataFilesAndTrashesTheMediaLeftovers()
    {
        string orphan = new string('b', 32) + ".png";
        _world.Data.Write("online-covers/" + orphan, 6);
        _world.Data.WriteOld("library-images/.tmp/0123.jpg", 2);
        _world.Media.WriteOld("Band/.wavemp-0123456789abcdef0123456789abcdef.tmp", 3);

        CleanupRemovalResult result = await CreateService().RemoveAsync(
            [CleanupCategory.OnlineCoversWithoutOwner, CleanupCategory.Leftovers]);

        result.Categories.Should().Equal(
            new CleanupCategoryResult(CleanupCategory.OnlineCoversWithoutOwner, 1, 6, 0),
            new CleanupCategoryResult(CleanupCategory.Leftovers, 2, 5, 0));
        File.Exists(_world.Data.Combine("online-covers/" + orphan)).Should().BeFalse();
        File.Exists(_world.Data.Combine("library-images/.tmp/0123.jpg")).Should().BeFalse();
        _trash.Files.Should().ContainSingle().Which.OriginalPath
            .Should().Be("Band/.wavemp-0123456789abcdef0123456789abcdef.tmp");
    }

    [Test]
    public async Task RemoveAsync_Cache_ClearsItAndCountsWhatWent()
    {
        _world.Cache.GetUsage().Returns(Usage(3, 300), Usage(0, 0));

        CleanupRemovalResult result = await CreateService().RemoveAsync([CleanupCategory.Cache]);

        result.Categories.Should().Equal(new CleanupCategoryResult(CleanupCategory.Cache, 3, 300, 0));
        await _cacheService.Received(1).ClearAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RemoveAsync_ScanHoldsTheMediaFolders_RemovesNothing()
    {
        _world.Media.Write("Band/booklet.pdf");
        using IDisposable scan = await _maintenanceLock.AcquireAsync();

        CleanupRemovalResult result = await CreateService().RemoveAsync([CleanupCategory.UnknownFiles]);

        result.Status.Should().Be(CleanupRemovalStatus.Busy);
        File.Exists(_world.Media.Combine("Band/booklet.pdf")).Should().BeTrue();
    }

    [Test]
    public async Task RemoveAsync_NoCategory_DoesNothing()
    {
        CleanupRemovalResult result = await CreateService().RemoveAsync([]);

        (result.Status, result.Categories.Count).Should().Be((CleanupRemovalStatus.Done, 0));
        await _world.Pictures.DidNotReceiveWithAnyArgs().GetAsync(default);
    }

    [Test]
    public async Task RemoveAsync_AfterAPreview_ForgetsThePreview()
    {
        _world.AddUnusedPicture("A/1.jpg");
        LibraryCleanupService service = CreateService();
        await service.PreviewAsync();

        await service.RemoveAsync([CleanupCategory.UnusedPictures]);

        _planCache.Find(DateTimeOffset.MinValue).Should().BeNull();
    }

    private static CacheUsage Usage(int count, long size)
    {
        return new CacheUsage(
            true,
            size,
            count,
            1_000_000,
            CacheAreaUsage.Empty,
            CacheAreaUsage.Empty,
            CacheAreaUsage.Empty);
    }

    private LibraryCleanupService CreateService(IMediaFileTrash? trash = null, ICleanupPlanner? planner = null)
    {
        return new LibraryCleanupService(
            planner ?? _world.CreatePlanner(),
            _planCache,
            trash ?? _trash,
            _world.Repository,
            _cacheService,
            _world.Cache,
            _scanner,
            _maintenanceLock,
            _writeLock,
            Microsoft.Extensions.Options.Options.Create(
                new LibraryCleanupOptions { BusyWait = TimeSpan.FromMilliseconds(50) }),
            TimeProvider.System,
            NullLogger<LibraryCleanupService>.Instance);
    }

    /// <summary>
    /// Always finds the same files of one category.
    /// </summary>
    private sealed class StaticPlanner(CleanupCategory category, params CleanupItem[] items) : ICleanupPlanner
    {
        public Task<CleanupPlan> PlanAsync(
            IReadOnlySet<CleanupCategory>? categories,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new CleanupPlan(
                new Dictionary<CleanupCategory, IReadOnlyList<CleanupItem>> { [category] = items },
                DateTimeOffset.UtcNow));
        }
    }
}
