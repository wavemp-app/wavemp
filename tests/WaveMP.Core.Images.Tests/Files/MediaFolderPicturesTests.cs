using System.Runtime.Versioning;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Images.Tests.Fakes;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Images.Tests.Files;

/// <summary>
/// Writes pictures into a media folder of the test. A file of the media folder is never replaced without a checked
/// copy, and never at all when pictures are moved there.
/// </summary>
[TestFixture]
public class MediaFolderPicturesTests
{
    private static readonly byte[] _picture = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static readonly byte[] _other = [0xFF, 0xD8, 0xFF, 0xE0, 9, 9];
    private static readonly Guid _source = Guid.NewGuid();

    private TemporaryDirectory _media = null!;
    private TemporaryDirectory _data = null!;
    private TimeProvider _clock = null!;
    private IReplacedPictureRepository _repository = null!;
    private List<ReplacedPicture> _recorded = null!;
    private FolderTrash _trash = null!;
    private MediaFolderPictures _pictures = null!;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _data = new TemporaryDirectory();
        IMediaFileLocator locator = Substitute.For<IMediaFileLocator>();
        locator.TryGetFullPath(_source, Arg.Any<string>(), out Arg.Any<string>()).Returns(call =>
        {
            call[2] = _media.Combine(call.ArgAt<string>(1));
            return true;
        });
        _clock = Substitute.For<TimeProvider>();
        _clock.GetUtcNow().Returns(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        _recorded = [];
        _repository = Substitute.For<IReplacedPictureRepository>();
        _repository.AddAsync(Arg.Any<IReadOnlyList<ReplacedPicture>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _recorded.AddRange(call.Arg<IReadOnlyList<ReplacedPicture>>());
                return Task.CompletedTask;
            });
        _trash = new FolderTrash(_media.Path);
        _pictures = new MediaFolderPictures(
            locator,
            new FakeSnapshot<LibrarySettings>(new LibrarySettings()),
            new ReplacedPictureArchive(
                _repository,
                Microsoft.Extensions.Options.Options.Create(new LibraryImageOptions { RootPath = _data.Path }),
                _clock,
                NullLogger<ReplacedPictureArchive>.Instance),
            _trash,
            _clock,
            NullLogger<MediaFolderPictures>.Instance);
        _media.CreateDirectory("Band/Album");
    }

    [TearDown]
    public void TearDown()
    {
        _media.Dispose();
        _data.Dispose();
    }

    [Test]
    public async Task WriteAsync_FreeName_WritesThePictureWithoutTemporaryFiles()
    {
        PictureWriteResult result = await AddAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.Written);
        result.ChangedPaths.Should().Equal("Band/Album/cover.jpg");
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(_picture);
        FilesOfAlbum().Should().Equal("cover.jpg");
    }

    [Test]
    public async Task AddAsync_NeverReplacesAPictureOfTheSameName()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/Cover.PNG"), _other);

        PictureWriteResult result = await AddAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.NameTaken);
        FilesOfAlbum().Should().Equal("Cover.PNG");
        File.ReadAllBytes(_media.Combine("Band/Album/Cover.PNG")).Should().Equal(_other);
        Directory.Exists(_data.Combine(LibraryImageOptions.ReplacedFolderName)).Should().BeFalse();
    }

    [Test]
    public async Task AddAsync_SameNameOtherContent_KeepsTheFile()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), _other);

        PictureWriteResult result = await AddAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.NameTaken);
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(_other);
    }

    [Test]
    public async Task WriteAsync_PictureOfAnEarlierRun_IsAlreadyThere()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), _picture);

        PictureWriteResult result = await AddAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.AlreadyThere);
        result.IsInPlace.Should().BeTrue();
        FilesOfAlbum().Should().Equal("cover.jpg");
    }

    [Test]
    public async Task AddAsync_LeavesOtherFilesAlone()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.mp3"), [1]);
        File.WriteAllBytes(_media.Combine("Band/Album/folder.jpg"), _other);

        PictureWriteResult result = await AddAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.Written);
        FilesOfAlbum().Should().Equal("cover.jpg", "cover.mp3", "folder.jpg");
    }

    [Test]
    public async Task ReplaceAsync_KeepsACheckedCopyOfEveryReplacedPicture()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.png"), [1, 2, 3]);
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), [4, 5]);
        File.WriteAllBytes(_media.Combine("Band/Album/Live.album.webp"), [6]);
        File.WriteAllBytes(_media.Combine("Band/Album/cover.flac"), [7]);

        PictureWriteResult result = await _pictures.ReplaceAsync(
            new PictureTarget(_source, "Band/Album", "cover", "jpg", ["Live.album"]),
            _picture);

        result.Status.Should().Be(PictureWriteStatus.Written);
        result.ChangedPaths.Should().BeEquivalentTo(
            "Band/Album/cover.jpg",
            "Band/Album/cover.png",
            "Band/Album/Live.album.webp");
        FilesOfAlbum().Should().Equal("cover.flac", "cover.jpg");
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(_picture);
        var copies = Directory
            .EnumerateFiles(_data.Combine(LibraryImageOptions.ReplacedFolderName), "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetFileName(path), File.ReadAllBytes);
        copies.Keys.Should().BeEquivalentTo("cover.png", "cover.jpg", "Live.album.webp");
        copies["cover.png"].Should().Equal(1, 2, 3);
        copies["cover.jpg"].Should().Equal(4, 5);
        copies["Live.album.webp"].Should().Equal(6);
    }

    [Test]
    public async Task ReplaceAsync_ReplacedPictures_GoIntoTheTrashInsteadOfBeingDeleted()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.png"), [1, 2, 3]);
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), [4, 5]);
        File.WriteAllBytes(_media.Combine("Band/Album/Live.album.webp"), [6]);

        PictureWriteResult result = await _pictures.ReplaceAsync(
            new PictureTarget(_source, "Band/Album", "cover", "jpg", ["Live.album"]),
            _picture);

        result.Status.Should().Be(PictureWriteStatus.Written);
        FilesOfAlbum().Should().Equal("cover.jpg");
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(_picture);
        _trash.Files.Select(file => (file.SourceId, file.OriginalPath, file.Reason)).Should().BeEquivalentTo([
            (_source, "Band/Album/cover.jpg", TrashReason.Replaced),
            (_source, "Band/Album/cover.png", TrashReason.Replaced),
            (_source, "Band/Album/Live.album.webp", TrashReason.Replaced),
        ]);
        _trash.Files.ToDictionary(file => file.OriginalPath, file => File.ReadAllBytes(_trash.FullPathOf(file)))
            .Should().BeEquivalentTo(new Dictionary<string, byte[]>
            {
                ["Band/Album/cover.jpg"] = [4, 5],
                ["Band/Album/cover.png"] = [1, 2, 3],
                ["Band/Album/Live.album.webp"] = [6],
            });
    }

    [Test]
    public async Task ReplaceAsync_TrashFails_ReplacesNothingAndLeavesNoTemporaryFile()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), _other);
        _trash.FailWith = TrashMoveStatus.Failed;

        PictureWriteResult result = await ReplaceAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.Unavailable);
        FilesOfAlbum().Should().Equal("cover.jpg");
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(_other);
    }

    [Test]
    public async Task ReplaceAsync_PictureWithTheNewContentUnderAnotherName_StaysOutOfTheTrash()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpeg"), _picture);

        PictureWriteResult result = await ReplaceAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.Written);
        _trash.Files.Should().BeEmpty();
        FilesOfAlbum().Should().Equal("cover.jpeg", "cover.jpg");
    }

    [Test]
    public async Task WriteAsync_ReplacedPicturesTwice_KeepsBothCopies()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), _other);
        await ReplaceAsync("cover");
        await _pictures.ReplaceAsync(
            new PictureTarget(_source, "Band/Album", "cover", "jpg"),
            new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 5 });

        Directory.EnumerateFiles(
                _data.Combine(LibraryImageOptions.ReplacedFolderName),
                "*",
                SearchOption.AllDirectories)
            .Select(File.ReadAllBytes)
            .Should().HaveCount(2)
            .And.ContainEquivalentOf(_other)
            .And.ContainEquivalentOf(_picture);
    }

    [Test]
    public async Task ReplaceAsync_DataFolderNotWritable_ReplacesNothing()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.png"), _other);
        // A file where the folder of the copies belongs: no copy can be made.
        File.WriteAllBytes(_data.Combine(LibraryImageOptions.ReplacedFolderName), [0]);

        PictureWriteResult result = await ReplaceAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.BackupFailed);
        _recorded.Should().BeEmpty();
        FilesOfAlbum().Should().Equal("cover.png");
        File.ReadAllBytes(_media.Combine("Band/Album/cover.png")).Should().Equal(_other);
    }

    [Test]
    public async Task WriteAsync_MissingFolder_IsUnavailable()
    {
        PictureWriteResult result = await _pictures.ReplaceAsync(
            new PictureTarget(_source, "Gone", "cover", "jpg"),
            _picture);

        result.Status.Should().Be(PictureWriteStatus.Unavailable);
        Directory.Exists(_media.Combine("Gone")).Should().BeFalse();
    }

    [Test]
    public async Task WriteAsync_UnknownSource_IsUnavailable()
    {
        PictureWriteResult result = await _pictures.AddAsync(
            new PictureTarget(Guid.NewGuid(), "Band/Album", "cover", "jpg"),
            _picture);

        result.Status.Should().Be(PictureWriteStatus.Unavailable);
    }

    [Test]
    [Platform(Exclude = "Win", Reason = "Folder permissions are checked through Unix file modes.")]
    [UnsupportedOSPlatform("windows")]
    public async Task WriteAsync_ReadOnlyFolder_IsUnavailableAndChangesNothing()
    {
        if (Environment.UserName == "root")
        {
            Assert.Ignore("root may write into every folder.");
        }

        File.WriteAllBytes(_media.Combine("Band/Album/cover.png"), _other);
        string folder = _media.Combine("Band/Album");
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            PictureWriteResult replaced = await ReplaceAsync("cover");
            PictureWriteResult moved = await AddAsync("Live.album");

            replaced.Status.Should().Be(PictureWriteStatus.Unavailable);
            moved.Status.Should().Be(PictureWriteStatus.Unavailable);
        }
        finally
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        FilesOfAlbum().Should().Equal("cover.png");
        File.ReadAllBytes(_media.Combine("Band/Album/cover.png")).Should().Equal(_other);
    }

    [Test]
    [Platform(Include = "Win", Reason = "Only Windows refuses to read a file another process opened exclusively.")]
    public async Task WriteAsync_LockedTarget_KeepsTheFileAndLeavesNoTemporaryFile()
    {
        string path = _media.Combine("Band/Album/cover.jpg");
        File.WriteAllBytes(path, _other);
        await using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            PictureWriteResult result = await ReplaceAsync("cover");

            result.Status.Should().NotBe(PictureWriteStatus.Written);
        }

        File.ReadAllBytes(path).Should().Equal(_other);
        FilesOfAlbum().Should().Equal("cover.jpg");
    }

    [Test]
    public async Task WriteAsync_StaleTemporaryFileOfAnInterruptedRun_IsRemoved()
    {
        string stale = _media.Combine("Band/Album/.wavemp-0123.tmp");
        string fresh = _media.Combine("Band/Album/.wavemp-4567.tmp");
        File.WriteAllBytes(stale, [1]);
        File.WriteAllBytes(fresh, [2]);
        File.SetLastWriteTimeUtc(stale, new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(fresh, new DateTime(2026, 11, 30, 11, 30, 0, DateTimeKind.Utc));
        File.WriteAllBytes(_media.Combine("Band/Album/.other.tmp"), [3]);

        await AddAsync("cover");

        FilesOfAlbum().Should().Equal(".other.tmp", ".wavemp-4567.tmp", "cover.jpg");
    }

    [Test]
    public async Task ReplaceAsync_RecordsEveryCopyWithItsPlaceSizeAndHash()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.png"), [1, 2, 3]);
        File.WriteAllBytes(_media.Combine("Band/Album/Live.album.webp"), [6]);

        await _pictures.ReplaceAsync(
            new PictureTarget(_source, "Band/Album", "cover", "jpg", ["Live.album"]),
            _picture);

        _recorded.Select(picture => (picture.SourceId, picture.DirectoryPath, picture.FileName, picture.Size))
            .Should().BeEquivalentTo([
                (_source, "Band/Album", "cover.png", 3L),
                (_source, "Band/Album", "Live.album.webp", 1L),
            ]);
        _recorded.Should().AllSatisfy(picture =>
        {
            byte[] copy = File.ReadAllBytes(Path.Combine(
                _data.Combine(LibraryImageOptions.ReplacedFolderName),
                picture.CopyPath));
            picture.Sha256.Should().Be(IReplacedPictureArchive.HashOf(copy));
            picture.ReplacedAt.Should().Be(_clock.GetUtcNow());
        });
    }

    [Test]
    public async Task ReplaceAsync_RecordingFails_ReplacesNothingAndLeavesNoCopy()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.png"), _other);
        _repository.AddAsync(Arg.Any<IReadOnlyList<ReplacedPicture>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("The database is gone.")));

        PictureWriteResult result = await ReplaceAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.BackupFailed);
        FilesOfAlbum().Should().Equal("cover.png");
        File.ReadAllBytes(_media.Combine("Band/Album/cover.png")).Should().Equal(_other);
        Directory.EnumerateFiles(_data.Path, "*", SearchOption.AllDirectories).Should().BeEmpty();
    }

    [Test]
    public async Task ReplaceAsync_ThePictureIsThereAlready_KeepsNoCopy()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), _picture);

        PictureWriteResult result = await ReplaceAsync("cover");

        result.Status.Should().Be(PictureWriteStatus.AlreadyThere);
        _recorded.Should().BeEmpty();
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(_picture);
    }

    [TestCase("cover.jpg")]
    [TestCase("COVER.JPEG")]
    [TestCase("Cover.webp")]
    public async Task AddAsync_AnyPictureOfTheName_IsNeverOverwrittenAlsoWhenRunAgain(string existing)
    {
        string path = _media.Combine("Band/Album/" + existing);
        File.WriteAllBytes(path, _other);
        DateTime written = File.GetLastWriteTimeUtc(path);

        PictureWriteResult first = await AddAsync("cover");
        PictureWriteResult second = await AddAsync("cover");

        (first.Status, second.Status).Should().Be((PictureWriteStatus.NameTaken, PictureWriteStatus.NameTaken));
        FilesOfAlbum().Should().Equal(existing);
        File.ReadAllBytes(path).Should().Equal(_other);
        File.GetLastWriteTimeUtc(path).Should().Be(written);
        _recorded.Should().BeEmpty();
        Directory.Exists(_data.Combine(LibraryImageOptions.ReplacedFolderName)).Should().BeFalse();
    }

    [Test]
    public async Task AddAsync_CompetingPictures_StayAsTheyAre()
    {
        File.WriteAllBytes(_media.Combine("Band/Album/Live.album.webp"), _other);

        PictureWriteResult result = await _pictures.AddAsync(
            new PictureTarget(_source, "Band/Album", "cover", "jpg", ["Live.album"]),
            _picture);

        result.Status.Should().Be(PictureWriteStatus.Written);
        FilesOfAlbum().Should().Equal("Live.album.webp", "cover.jpg");
        File.ReadAllBytes(_media.Combine("Band/Album/Live.album.webp")).Should().Equal(_other);
    }

    private Task<PictureWriteResult> AddAsync(string baseName)
    {
        return _pictures.AddAsync(new PictureTarget(_source, "Band/Album", baseName, "jpg"), _picture);
    }

    private Task<PictureWriteResult> ReplaceAsync(string baseName)
    {
        return _pictures.ReplaceAsync(new PictureTarget(_source, "Band/Album", baseName, "jpg"), _picture);
    }

    private string[] FilesOfAlbum()
    {
        return [.. Directory.EnumerateFiles(_media.Combine("Band/Album"))
            .Select(path => Path.GetFileName(path))
            .Order(StringComparer.Ordinal)];
    }
}
