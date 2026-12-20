using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Caching.Stores;
using WaveMP.Core.Cleanup.Categories;
using WaveMP.Core.Cleanup.Plans;
using WaveMP.Core.Cleanup.Tests.Fakes;
using WaveMP.Core.Images.Usages;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Cleanup.Tests.Plans;

/// <summary>
/// Lists the files of every category of the clean-up from the library, the media folders, the data folder and the
/// cache of a test, and leaves out what must never be touched.
/// </summary>
[TestFixture]
public class CleanupPlannerTests
{
    private CleanupWorld _world = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new CleanupWorld();
    }

    [TearDown]
    public void TearDown()
    {
        _world.Dispose();
    }

    [Test]
    public async Task PlanAsync_UnusedPictures_ListsThoseOnTheDiskWithTheirMediaFolder()
    {
        _world.AddUnusedPicture("Band/Album/folder.jpg", 4);
        _world.AddUnusedPicture("Band/artist old.png", 2);
        _world.UnusedPictures.Add(new UnusedPictureFile(
            Guid.NewGuid(),
            _world.Source.Id,
            "Band/gone.jpg",
            9,
            DateTimeOffset.UtcNow));

        CleanupPlan plan = await PlanAsync(CleanupCategory.UnusedPictures);

        plan.Of(CleanupCategory.UnusedPictures).Select(item => (item.Path, item.Size, item.Removal)).Should().Equal(
            ("Band/Album/folder.jpg", 4L, CleanupRemoval.Trash),
            ("Band/artist old.png", 2L, CleanupRemoval.Trash));
        plan.Of(CleanupCategory.UnusedPictures).Should().OnlyContain(item =>
            item.SourceId == _world.Source.Id && item.SourceName == "Music");
    }

    [Test]
    public async Task PlanAsync_PicturesOfInactiveOrMissingMediaFolders_AreLeftOut()
    {
        using Testing.Files.TemporaryDirectory inactiveRoot = new();
        MediaSourceInfo inactive = _world.Sources.Add(inactiveRoot.Path, "Old disk", isActive: false);
        MediaSourceInfo missing = _world.Sources.Add(_world.Media.Combine("not-mounted"), "Missing");
        _world.AddUnusedPicture("folder.jpg", source: inactive);
        _world.UnusedPictures.Add(new UnusedPictureFile(Guid.NewGuid(), missing.Id, "x.jpg", 1, DateTimeOffset.UtcNow));

        CleanupPlan plan = await PlanAsync(CleanupCategory.UnusedPictures);

        plan.Of(CleanupCategory.UnusedPictures).Should().BeEmpty();
    }

    [Test]
    public async Task PlanAsync_UnusedLyrics_ListsTheLyricsFilesWithoutASong()
    {
        _world.AddLyricsWithoutTrack("Band/Album/Old Song.lrc", 12);

        CleanupPlan plan = await PlanAsync(CleanupCategory.UnusedLyrics);

        plan.Of(CleanupCategory.UnusedLyrics).Should().ContainSingle().Which.Should().Match<CleanupItem>(item =>
            item.Path == "Band/Album/Old Song.lrc" && item.Size == 12 && item.Removal == CleanupRemoval.Trash);
    }

    [Test]
    public async Task PlanAsync_ReplacedPictureCopies_ListsEveryCopyWithItsEntryIfItHasOne()
    {
        var entry = Guid.NewGuid();
        _world.Data.Write("library-images/replaced/20261202T101500-a/cover.png", 30);
        _world.Data.Write("library-images/replaced/20261203T101500-b/artist.jpg", 20);
        _world.Data.Write("library-images/.tmp/unfinished.jpg");
        _world.PictureCopies.Add(new ReplacedCopyRow(entry, "20261202T101500-a/cover.png"));

        CleanupPlan plan = await PlanAsync(CleanupCategory.ReplacedPictureCopies);

        plan.Of(CleanupCategory.ReplacedPictureCopies)
            .Select(item => (item.Path, item.Size, item.EntryId, item.Removal))
            .Should().Equal(
                ("library-images/replaced/20261202T101500-a/cover.png", 30L, entry, CleanupRemoval.Delete),
                ("library-images/replaced/20261203T101500-b/artist.jpg", 20L, (Guid?)null, CleanupRemoval.Delete));
    }

    [Test]
    public async Task PlanAsync_ReplacedLyricsCopies_ListsEveryCopyWithItsEntry()
    {
        var entry = Guid.NewGuid();
        _world.Data.Write("lyrics/replaced/20261207T101500-c/Song.lrc", 8);
        _world.LyricsCopies.Add(new ReplacedCopyRow(entry, "20261207T101500-c/Song.lrc"));

        CleanupPlan plan = await PlanAsync(CleanupCategory.ReplacedLyricsCopies);

        plan.Of(CleanupCategory.ReplacedLyricsCopies).Should().ContainSingle().Which.Should().Match<CleanupItem>(
            item => item.Path == "lyrics/replaced/20261207T101500-c/Song.lrc" && item.EntryId == entry
                && item.SourceId == null);
    }

    [Test]
    public async Task PlanAsync_OnlineCovers_ListsOnlyThoseWithoutAnAlbumOrSong()
    {
        string owned = new string('a', 32) + ".jpg";
        string orphan = new string('b', 32) + ".png";
        _world.Data.Write("online-covers/" + owned, 5);
        _world.Data.Write("online-covers/" + orphan, 6);
        _world.KnownOnlineCovers.Add(owned);

        CleanupPlan plan = await PlanAsync(CleanupCategory.OnlineCoversWithoutOwner);

        plan.Of(CleanupCategory.OnlineCoversWithoutOwner).Should().ContainSingle().Which.Path
            .Should().Be("online-covers/" + orphan);
    }

    [Test]
    public async Task PlanAsync_EmptyFoldersAndUnknownFiles_ComeFromTheMediaFolders()
    {
        _world.Media.CreateDirectory("Band/Empty Album");
        _world.Media.Write("Band/Album/01 Song.flac");
        _world.Media.Write("Band/Album/booklet.pdf", 3);

        CleanupPlan plan = await PlanAsync(CleanupCategory.EmptyFolders, CleanupCategory.UnknownFiles);

        plan.Of(CleanupCategory.EmptyFolders).Should().ContainSingle().Which.Should().Match<CleanupItem>(item =>
            item.Path == "Band/Empty Album" && item.Removal == CleanupRemoval.Delete
            && item.FullPath == _world.Media.Combine("Band/Empty Album"));
        plan.Of(CleanupCategory.UnknownFiles).Should().ContainSingle().Which.Should().Match<CleanupItem>(item =>
            item.Path == "Band/Album/booklet.pdf" && item.Size == 3 && item.Removal == CleanupRemoval.Trash);
    }

    [Test]
    public async Task PlanAsync_ImportFolderInsideTheMediaFolder_IsNeverLookedAt()
    {
        using Testing.Files.TemporaryDirectory media = new();
        _world.Sources.List.Clear();
        MediaSourceInfo source = _world.Sources.Add(media.Path);
        string import = media.CreateDirectory("import");
        media.Write("import/booklet.pdf");
        media.CreateDirectory("import/Empty");
        _world.AddUnusedPicture("import/folder.jpg", source: source);

        CleanupPlan plan = await _world.CreatePlanner(import).PlanAsync(null);

        plan.Of(CleanupCategory.UnknownFiles).Should().BeEmpty();
        plan.Of(CleanupCategory.EmptyFolders).Should().BeEmpty();
        plan.Of(CleanupCategory.UnusedPictures).Should().BeEmpty();
    }

    [Test]
    public async Task PlanAsync_Leftovers_ListsOldUnfinishedFilesOfTheMediaAndTheDataFolder()
    {
        _world.Media.WriteOld("Band/Album/.wavemp-0123456789abcdef0123456789abcdef.tmp", 4);
        _world.Media.Write("Band/Album/.wavemp-fedcba9876543210fedcba9876543210.tmp");
        _world.Data.WriteOld("library-images/.tmp/0123.jpg", 6);
        _world.Data.WriteOld("online-covers/" + new string('c', 32) + ".jpg.tmp", 7);
        _world.Data.WriteOld("online-covers/" + new string('d', 32) + ".jpg", 8);

        CleanupPlan plan = await PlanAsync(CleanupCategory.Leftovers);

        plan.Of(CleanupCategory.Leftovers).Select(item => (item.Path, item.Removal)).Should().Equal(
            ("Band/Album/.wavemp-0123456789abcdef0123456789abcdef.tmp", CleanupRemoval.Trash),
            ("library-images/.tmp/0123.jpg", CleanupRemoval.Delete),
            ("online-covers/" + new string('c', 32) + ".jpg.tmp", CleanupRemoval.Delete));
    }

    [Test]
    public async Task PlanAsync_LeftoversInAFolderOfARunningOrganizeItem_AreKeptForItsRecovery()
    {
        _world.Media.WriteOld("Band/Album/.wavemp-move-0123456789abcdef0123456789abcdef.flac");
        _world.Media.WriteOld("Band/Other/.wavemp-0123456789abcdef0123456789abcdef.tmp");
        OrganizeItem item = new()
        {
            OperationId = Guid.NewGuid(),
            Sequence = 0,
            Kind = OrganizeItemKind.Track,
            Status = OrganizeItemStatus.Running,
            SourceId = _world.Source.Id,
            FromDirectoryPath = "Band/Album",
            FromBaseName = "Song",
            ToDirectoryPath = "Band/Album",
            ToBaseName = "song",
            DisplayTitle = "Song",
        };
        item.Moves.Add(new OrganizeFileMove
        {
            ItemId = item.Id,
            Sequence = 0,
            SourceId = _world.Source.Id,
            FileKind = OrganizeFileKind.Audio,
            FromPath = "Band/Album/Song.flac",
            ToPath = "Band/Album/song.flac",
            TempPath = "Band/Album/.wavemp-move-0123456789abcdef0123456789abcdef.flac",
            Size = 1,
            ModifiedAt = DateTimeOffset.UtcNow,
            Status = OrganizeMoveStatus.Pending,
        });
        _world.RunningItems.Add(item);

        CleanupPlan plan = await PlanAsync(CleanupCategory.Leftovers);

        plan.Of(CleanupCategory.Leftovers).Should().ContainSingle().Which.Path
            .Should().Be("Band/Other/.wavemp-0123456789abcdef0123456789abcdef.tmp");
    }

    [Test]
    public async Task PlanAsync_Cache_ListsTheFilesOfTheCacheRelativeToTheDataFolder()
    {
        DateTimeOffset usedAt = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        _world.CacheFiles.Add(new CachedFile(CacheArea.Covers, "ab/picture-96.webp", 100, usedAt));
        _world.CacheFiles.Add(new CachedFile(CacheArea.Transcodes, "x/segment-1.ts", 50, usedAt));

        CleanupPlan plan = await PlanAsync(CleanupCategory.Cache);

        plan.Of(CleanupCategory.Cache).Select(item => (item.Path, item.Size, item.Removal, item.ModifiedAt))
            .Should().Equal(
                ("cache/covers/ab/picture-96.webp", 100L, CleanupRemoval.Clear, (DateTimeOffset?)usedAt),
                ("cache/transcodes/x/segment-1.ts", 50L, CleanupRemoval.Clear, (DateTimeOffset?)usedAt));
    }

    [Test]
    public async Task PlanAsync_AllCategories_LooksAtEveryCategoryAndOnlyAtTheWantedOnes()
    {
        CleanupPlan all = await _world.CreatePlanner().PlanAsync(null);
        CleanupPlan one = await PlanAsync(CleanupCategory.Cache);

        all.Items.Keys.Should().BeEquivalentTo(CleanupCategories.All);
        one.Items.Keys.Should().Equal(CleanupCategory.Cache);
        await _world.Pictures.Received(1).GetAsync(Arg.Any<CancellationToken>());
    }

    private Task<CleanupPlan> PlanAsync(params CleanupCategory[] categories)
    {
        return _world.CreatePlanner().PlanAsync(categories.ToHashSet());
    }
}
