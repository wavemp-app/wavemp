using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Encodings;
using WaveMP.Core.Images.Files;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Images.Placements;
using WaveMP.Core.Images.Tests.Fakes;
using WaveMP.Core.Images.Versions;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Settings.Groups;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Images.Tests.Covers;

/// <summary>
/// Sets covers in a media folder and a data folder of the test; the library is simulated.
/// </summary>
[TestFixture]
public class LibraryCoverServiceTests
{
    private static readonly byte[] _jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1];
    private static readonly Guid _source = Guid.NewGuid();
    private static readonly Guid _album = Guid.NewGuid();
    private static readonly Guid _otherAlbum = Guid.NewGuid();
    private static readonly Guid _track = Guid.NewGuid();
    private static readonly Guid _release = Guid.NewGuid();

    private TemporaryDirectory _media = null!;
    private TemporaryDirectory _data = null!;
    private ILibraryImageRepository _images = null!;
    private IOnlineMetadataRepository _repository = null!;
    private FolderCoverFiles _files = null!;
    private ILibraryScanner _scanner = null!;
    private IImageNormalizer _normalizer = null!;
    private FakeSnapshot<LibrarySettings> _librarySettings = null!;
    private List<AlbumFolder> _albumsInFolder = null!;
    private FakeReplacedPictureRepository _replaced = null!;
    private PictureVersions _versions = null!;
    private LibraryCoverService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _data = new TemporaryDirectory();
        _media.CreateDirectory("Band/Reise");
        _albumsInFolder = [new AlbumFolder(_album, _source, "Band/Reise", "Reise, Reise")];
        _images = Substitute.For<ILibraryImageRepository>();
        _images.GetAlbumFoldersAsync(_album, Arg.Any<CancellationToken>())
            .Returns(new AlbumImageFoldersRow(_album, "Reise, Reise", [new(_source, "Band/Reise", 3)]));
        _images.GetAlbumFoldersAsync(_otherAlbum, Arg.Any<CancellationToken>())
            .Returns(new AlbumImageFoldersRow(_otherAlbum, "Mutter", [new(_source, "Band/Reise", 2)]));
        _images.ListAlbumFoldersAtAsync(_source, "Band/Reise", Arg.Any<CancellationToken>())
            .Returns(_ => _albumsInFolder);
        _repository = Substitute.For<IOnlineMetadataRepository>();
        _repository.SetOnlineCoverAsync(Arg.Any<OnlineCover>(), Arg.Any<CancellationToken>())
            .Returns((true, (string?)null));
        _repository.RemoveOnlineCoverAsync(Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns((string?)null);
        _repository.FindTrackAsync(_track, Arg.Any<CancellationToken>())
            .Returns(new OnlineTrackRow(_track, _source, "Band/Reise", "Reise, Reise", _album, null));
        _files = new FolderCoverFiles(_data.Combine("online-covers"));
        IMediaFileLocator locator = Substitute.For<IMediaFileLocator>();
        locator.TryGetFullPath(_source, Arg.Any<string>(), out Arg.Any<string>()).Returns(call =>
        {
            call[2] = _media.Combine(call.ArgAt<string>(1));
            return true;
        });
        _scanner = Substitute.For<ILibraryScanner>();
        _normalizer = Substitute.For<IImageNormalizer>();
        _librarySettings = new FakeSnapshot<LibrarySettings>(new LibrarySettings());
        IOptions<LibraryImageOptions> options = Microsoft.Extensions.Options.Options.Create(
            new LibraryImageOptions { RootPath = _data.Combine(LibraryImageOptions.FolderName) });
        _replaced = new FakeReplacedPictureRepository();
        ReplacedPictureArchive archive = new(
            _replaced,
            options,
            TimeProvider.System,
            NullLogger<ReplacedPictureArchive>.Instance);
        LibraryImageTargets targets = new(_images, _repository);
        _versions = new PictureVersions(
            targets,
            Substitute.For<IArtistPictureRepository>(),
            _replaced,
            archive,
            locator,
            _librarySettings,
            NullLogger<PictureVersions>.Instance);
        _service = new LibraryCoverService(
            _normalizer,
            targets,
            new MediaFolderPictures(
                locator,
                _librarySettings,
                archive,
                new FolderTrash(_media.Path),
                TimeProvider.System,
                NullLogger<MediaFolderPictures>.Instance),
            _versions,
            _repository,
            _files,
            _scanner,
            _librarySettings,
            options,
            TimeProvider.System,
            NullLogger<LibraryCoverService>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        _media.Dispose();
        _data.Dispose();
    }

    [Test]
    public async Task SaveAsync_AlbumInAFolderOfItsOwn_WritesCoverJpgAndReadsTheFolder()
    {
        LibraryCoverSaveResult result = await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, _release);

        result.Should().Be(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder));
        File.ReadAllBytes(_media.Combine("Band/Reise/cover.jpg")).Should().Equal(_jpeg);
        await _scanner.Received(1).RefreshFolderAsync(
            _source,
            "Band/Reise",
            Arg.Is<IReadOnlyCollection<string>>(changed => changed.SequenceEqual(new[] { "Band/Reise/cover.jpg" })),
            Arg.Any<CancellationToken>());
        await _repository.Received(1).RemoveOnlineCoverAsync(_album, null, Arg.Any<CancellationToken>());
        _files.ListFileNames().Should().BeEmpty();
    }

    [Test]
    public async Task SaveAsync_TwoAlbumsInOneFolder_EachIsNamedAfterItsAlbum()
    {
        _albumsInFolder.Add(new AlbumFolder(_otherAlbum, _source, "Band/Reise", "Mutter"));
        byte[] other = [.. _jpeg, 7];

        await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);
        await _service.SaveAsync(LibraryCoverOwner.Album(_otherAlbum), other, null);

        FilesOf("Band/Reise").Should().Equal("Mutter.album.jpg", "Reise, Reise.album.jpg");
        File.ReadAllBytes(_media.Combine("Band/Reise/Reise, Reise.album.jpg")).Should().Equal(_jpeg);
        File.ReadAllBytes(_media.Combine("Band/Reise/Mutter.album.jpg")).Should().Equal(other);
    }

    [Test]
    public async Task SaveAsync_SongWithTheNameOfTheAlbum_DoesNotCollideWithTheAlbumCover()
    {
        _albumsInFolder.Add(new AlbumFolder(_otherAlbum, _source, "Band/Reise", "Mutter"));
        byte[] song = [.. _jpeg, 9];

        await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);
        await _service.SaveAsync(LibraryCoverOwner.Track(_track), song, null);

        FilesOf("Band/Reise").Should().Equal("Reise, Reise.album.jpg", "Reise, Reise.jpg");
        File.ReadAllBytes(_media.Combine("Band/Reise/Reise, Reise.album.jpg")).Should().Equal(_jpeg);
        File.ReadAllBytes(_media.Combine("Band/Reise/Reise, Reise.jpg")).Should().Equal(song);
    }

    [Test]
    public async Task SaveAsync_CoverThatHidesTheNewOne_IsMovedAsideWithACopy()
    {
        File.WriteAllBytes(_media.Combine("Band/Reise/Reise, Reise.album.png"), [1, 2]);
        File.WriteAllBytes(_media.Combine("Band/Reise/folder.jpg"), [3]);

        await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);

        FilesOf("Band/Reise").Should().Equal("cover.jpg", "folder.jpg");
        Directory.EnumerateFiles(
                _data.Combine(LibraryImageOptions.FolderName + "/" + LibraryImageOptions.ReplacedFolderName),
                "*",
                SearchOption.AllDirectories)
            .Select(Path.GetFileName)
            .Should().Equal("Reise, Reise.album.png");
    }

    [Test]
    public async Task SaveAsync_OtherAlbumWithTheSameKey_KeepsTheCoverInTheDataFolder()
    {
        _albumsInFolder.Add(new AlbumFolder(_otherAlbum, _source, "Band/Reise", "Reise Reise"));

        LibraryCoverSaveResult result = await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, _release);

        result.Storage.Should().Be(LibraryImageStorage.DataFolder);
        FilesOf("Band/Reise").Should().BeEmpty();
        await _repository.Received(1).SetOnlineCoverAsync(
            Arg.Is<OnlineCover>(cover => cover.AlbumId == _album && cover.ReleaseId == _release),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SaveAsync_FolderNotReachable_KeepsTheCoverInTheDataFolder()
    {
        Directory.Delete(_media.Combine("Band/Reise"));

        LibraryCoverSaveResult result = await _service.SaveAsync(LibraryCoverOwner.Track(_track), _jpeg, null);

        result.Storage.Should().Be(LibraryImageStorage.DataFolder);
        string stored = _files.ListFileNames().Should().ContainSingle().Subject;
        await _repository.Received(1).SetOnlineCoverAsync(
            Arg.Is<OnlineCover>(cover =>
                cover.AlbumId == null
                && cover.TrackId == _track
                && cover.FileName == stored
                && cover.MimeType == "image/jpeg"
                && cover.Size == _jpeg.Length
                && cover.ReleaseId == null),
            Arg.Any<CancellationToken>());
        _scanner.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task SaveAsync_ImageTypeNotReadByTheLibrary_KeepsTheCoverInTheDataFolder()
    {
        _librarySettings.Current = new LibrarySettings { ImageExtensions = ["png"] };

        LibraryCoverSaveResult result = await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);

        result.Storage.Should().Be(LibraryImageStorage.DataFolder);
        FilesOf("Band/Reise").Should().BeEmpty();
    }

    [Test]
    public async Task SaveAsync_UnknownAlbum_IsNotFound()
    {
        LibraryCoverSaveResult result = await _service.SaveAsync(LibraryCoverOwner.Album(Guid.NewGuid()), _jpeg, null);

        result.Status.Should().Be(LibraryCoverSaveStatus.NotFound);
        _files.ListFileNames().Should().BeEmpty();
    }

    [Test]
    public async Task SaveAsync_OwnerGoneMeanwhile_RemovesThePictureAgain()
    {
        _librarySettings.Current = new LibrarySettings { ImageExtensions = ["png"] };
        _repository.SetOnlineCoverAsync(Arg.Any<OnlineCover>(), Arg.Any<CancellationToken>())
            .Returns((false, (string?)null));

        LibraryCoverSaveResult result = await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);

        result.Status.Should().Be(LibraryCoverSaveStatus.NotFound);
        _files.ListFileNames().Should().BeEmpty();
    }

    [Test]
    public async Task SaveAsync_NeitherFolderWritable_IsUnavailable()
    {
        Directory.Delete(_media.Combine("Band/Reise"));
        _files.FailSaving = true;

        LibraryCoverSaveResult result = await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);

        result.Status.Should().Be(LibraryCoverSaveStatus.Unavailable);
        await _repository.DidNotReceive().SetOnlineCoverAsync(Arg.Any<OnlineCover>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AddAsync_AlbumWithAPictureOfAnEarlierName_WritesCoverJpgAndKeepsTheOtherPicture()
    {
        File.WriteAllBytes(_media.Combine("Band/Reise/folder.jpg"), [3]);

        LibraryCoverSaveResult result = await _service.AddAsync(LibraryCoverOwner.Album(_album), _jpeg);

        result.Should().Be(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder));
        FilesOf("Band/Reise").Should().Equal("cover.jpg", "folder.jpg");
        File.ReadAllBytes(_media.Combine("Band/Reise/cover.jpg")).Should().Equal(_jpeg);
        _replaced.Pictures.Should().BeEmpty();
        await _scanner.Received(1).RefreshFolderAsync(
            _source,
            "Band/Reise",
            Arg.Is<IReadOnlyCollection<string>>(changed => changed.SequenceEqual(new[] { "Band/Reise/cover.jpg" })),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AddAsync_FixedNameTakenByAnotherPicture_ReplacesNothing()
    {
        File.WriteAllBytes(_media.Combine("Band/Reise/cover.png"), [1, 2]);

        LibraryCoverSaveResult result = await _service.AddAsync(LibraryCoverOwner.Album(_album), _jpeg);

        result.Status.Should().Be(LibraryCoverSaveStatus.NameTaken);
        FilesOf("Band/Reise").Should().Equal("cover.png");
        File.ReadAllBytes(_media.Combine("Band/Reise/cover.png")).Should().Equal([1, 2]);
        _replaced.Pictures.Should().BeEmpty();
        _files.ListFileNames().Should().BeEmpty();
        _scanner.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task AddAsync_FolderNotReachable_KeepsThePictureInTheDataFolder()
    {
        Directory.Delete(_media.Combine("Band/Reise"));

        LibraryCoverSaveResult result = await _service.AddAsync(LibraryCoverOwner.Album(_album), _jpeg);

        result.Storage.Should().Be(LibraryImageStorage.DataFolder);
        _files.ListFileNames().Should().ContainSingle();
        await _repository.Received(1).SetOnlineCoverAsync(
            Arg.Is<OnlineCover>(cover => cover.AlbumId == _album && cover.ReleaseId == null),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AddAsync_Song_WritesThePictureWithTheBaseNameOfTheSong()
    {
        LibraryCoverSaveResult result = await _service.AddAsync(LibraryCoverOwner.Track(_track), _jpeg);

        result.Should().Be(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder));
        FilesOf("Band/Reise").Should().Equal("Reise, Reise.jpg");
    }

    [Test]
    public async Task AddAsync_NoPicture_ChangesNothing()
    {
        LibraryCoverSaveResult result = await _service.AddAsync(LibraryCoverOwner.Album(_album), [1, 2, 3]);

        result.Status.Should().Be(LibraryCoverSaveStatus.UnsupportedFormat);
        FilesOf("Band/Reise").Should().BeEmpty();
    }

    [Test]
    public async Task UploadAsync_Picture_IsWrittenAnew()
    {
        byte[] uploaded = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
        _normalizer.NormalizeAsync(Arg.Any<ReadOnlyMemory<byte>>(), 2000, false, Arg.Any<CancellationToken>())
            .Returns(new ImageNormalizeResult(ImageNormalizeStatus.Normalized, _jpeg));

        LibraryCoverSaveResult result = await _service.UploadAsync(LibraryCoverOwner.Album(_album), uploaded);

        result.Storage.Should().Be(LibraryImageStorage.MediaFolder);
        File.ReadAllBytes(_media.Combine("Band/Reise/cover.jpg")).Should().Equal(_jpeg);
    }

    [Test]
    public async Task UploadAsync_FrontCoverOfARelease_IsWrittenAnewAndKeepsItsRelease()
    {
        _albumsInFolder.Add(new AlbumFolder(_otherAlbum, _source, "Band/Reise", "Reise Reise"));
        _normalizer.NormalizeAsync(Arg.Any<ReadOnlyMemory<byte>>(), 2000, false, Arg.Any<CancellationToken>())
            .Returns(new ImageNormalizeResult(ImageNormalizeStatus.Normalized, _jpeg));

        LibraryCoverSaveResult result = await _service.UploadAsync(
            LibraryCoverOwner.Album(_album),
            new byte[] { 0xFF, 0xD8, 0xFF, 1 },
            _release);

        result.Storage.Should().Be(LibraryImageStorage.DataFolder);
        await _repository.Received(1).SetOnlineCoverAsync(
            Arg.Is<OnlineCover>(cover => cover.ReleaseId == _release && cover.Size == _jpeg.LongLength),
            Arg.Any<CancellationToken>());
    }

    [TestCase(ImageNormalizeStatus.UnsupportedFormat, LibraryCoverSaveStatus.UnsupportedFormat)]
    [TestCase(ImageNormalizeStatus.Unreadable, LibraryCoverSaveStatus.Unreadable)]
    [TestCase(ImageNormalizeStatus.Unavailable, LibraryCoverSaveStatus.Unavailable)]
    public async Task UploadAsync_InvalidPicture_ChangesNothing(
        ImageNormalizeStatus normalized,
        LibraryCoverSaveStatus expected)
    {
        _normalizer.NormalizeAsync(Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<int>(), false, Arg.Any<CancellationToken>())
            .Returns(new ImageNormalizeResult(normalized));

        LibraryCoverSaveResult result = await _service.UploadAsync(LibraryCoverOwner.Album(_album), new byte[] { 1 });

        result.Status.Should().Be(expected);
        FilesOf("Band/Reise").Should().BeEmpty();
        _files.ListFileNames().Should().BeEmpty();
    }

    [Test]
    public async Task SaveAsync_ReplacesTheCover_ListsTheEarlierOneAsVersion()
    {
        byte[] earlier = [.. _jpeg, 1, 2, 3];
        File.WriteAllBytes(_media.Combine("Band/Reise/cover.jpg"), earlier);

        await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);

        IReadOnlyList<PictureVersion>? versions = await _versions.ListAsync(PictureOwner.Album(_album));
        PictureVersion version = versions.Should().ContainSingle().Subject;
        (version.FileName, version.Size, version.IsCurrent).Should().Be(("cover.jpg", earlier.LongLength, false));
        (await _versions.ReadAsync(version.Id))!.Content.Should().Equal(earlier);
        (await _versions.ListAsync(PictureOwner.Track(_track))).Should().BeEmpty();
    }

    [Test]
    public async Task RestoreAsync_EarlierCover_WritesItByteForByteAndKeepsTheCurrentOne()
    {
        byte[] earlier = [.. _jpeg, 1, 2, 3];
        File.WriteAllBytes(_media.Combine("Band/Reise/cover.jpg"), earlier);
        await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);
        Guid versionId = (await _versions.ListAsync(PictureOwner.Album(_album)))!.Single().Id;

        LibraryCoverSaveResult result = await _service.RestoreAsync(LibraryCoverOwner.Album(_album), versionId);

        result.Should().Be(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder));
        File.ReadAllBytes(_media.Combine("Band/Reise/cover.jpg")).Should().Equal(earlier);
        IReadOnlyList<PictureVersion> versions = (await _versions.ListAsync(PictureOwner.Album(_album)))!;
        versions.Should().HaveCount(2);
        versions.Single(version => version.Id == versionId).IsCurrent.Should().BeTrue();
        PictureVersion replaced = versions.Single(version => version.Id != versionId);
        replaced.IsCurrent.Should().BeFalse();
        (await _versions.ReadAsync(replaced.Id))!.Content.Should().Equal(_jpeg);
    }

    [Test]
    public async Task RestoreAsync_TheCurrentCoverAgain_ChangesNothing()
    {
        byte[] earlier = [.. _jpeg, 1];
        File.WriteAllBytes(_media.Combine("Band/Reise/cover.jpg"), earlier);
        await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);
        Guid versionId = (await _versions.ListAsync(PictureOwner.Album(_album)))!.Single().Id;
        await _service.RestoreAsync(LibraryCoverOwner.Album(_album), versionId);

        LibraryCoverSaveResult again = await _service.RestoreAsync(LibraryCoverOwner.Album(_album), versionId);

        again.Status.Should().Be(LibraryCoverSaveStatus.Saved);
        _replaced.Pictures.Should().HaveCount(2);
        File.ReadAllBytes(_media.Combine("Band/Reise/cover.jpg")).Should().Equal(earlier);
    }

    [Test]
    public async Task RestoreAsync_VersionOfAnotherPlaceOrUnknown_ChangesNothing()
    {
        File.WriteAllBytes(_media.Combine("Band/Reise/cover.jpg"), [.. _jpeg, 1]);
        await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);
        Guid albumVersion = (await _versions.ListAsync(PictureOwner.Album(_album)))!.Single().Id;

        LibraryCoverSaveResult otherOwner = await _service.RestoreAsync(LibraryCoverOwner.Track(_track), albumVersion);
        LibraryCoverSaveResult unknown = await _service.RestoreAsync(LibraryCoverOwner.Album(_album), Guid.NewGuid());
        LibraryCoverSaveResult noAlbum = await _service.RestoreAsync(
            LibraryCoverOwner.Album(Guid.NewGuid()),
            albumVersion);

        otherOwner.Status.Should().Be(LibraryCoverSaveStatus.VersionNotFound);
        unknown.Status.Should().Be(LibraryCoverSaveStatus.VersionNotFound);
        noAlbum.Status.Should().Be(LibraryCoverSaveStatus.NotFound);
        File.ReadAllBytes(_media.Combine("Band/Reise/cover.jpg")).Should().Equal(_jpeg);
        FilesOf("Band/Reise").Should().Equal("cover.jpg");
    }

    [Test]
    public async Task RestoreAsync_DamagedCopy_ChangesNothing()
    {
        File.WriteAllBytes(_media.Combine("Band/Reise/cover.jpg"), [.. _jpeg, 1]);
        await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);
        ReplacedPicture kept = _replaced.Pictures.Single();
        string copy = Path.Combine(
            _data.Combine(LibraryImageOptions.FolderName + "/" + LibraryImageOptions.ReplacedFolderName),
            kept.CopyPath);
        File.WriteAllBytes(copy, [.. _jpeg, 2]);

        LibraryCoverSaveResult result = await _service.RestoreAsync(LibraryCoverOwner.Album(_album), kept.Id);

        result.Status.Should().Be(LibraryCoverSaveStatus.VersionDamaged);
        File.ReadAllBytes(_media.Combine("Band/Reise/cover.jpg")).Should().Equal(_jpeg);
    }

    [Test]
    public async Task SaveAsync_CopyOfTheReplacedCoverFails_ReplacesNothingAndKeepsNothingElsewhere()
    {
        byte[] earlier = [.. _jpeg, 1];
        File.WriteAllBytes(_media.Combine("Band/Reise/cover.jpg"), earlier);
        Directory.CreateDirectory(_data.Combine(LibraryImageOptions.FolderName));
        // A file where the folder of the copies belongs: no copy can be made.
        string replacedFolder = _data.Combine(
            LibraryImageOptions.FolderName + "/" + LibraryImageOptions.ReplacedFolderName);
        File.WriteAllBytes(replacedFolder, [0]);

        LibraryCoverSaveResult result = await _service.SaveAsync(LibraryCoverOwner.Album(_album), _jpeg, null);

        result.Status.Should().Be(LibraryCoverSaveStatus.BackupFailed);
        File.ReadAllBytes(_media.Combine("Band/Reise/cover.jpg")).Should().Equal(earlier);
        _files.ListFileNames().Should().BeEmpty();
        await _repository.DidNotReceiveWithAnyArgs().SetOnlineCoverAsync(default!, default);
        await _scanner.DidNotReceiveWithAnyArgs().RefreshFolderAsync(default, default!, default!, default);
    }

    private string[] FilesOf(string folder)
    {
        return [.. Directory.EnumerateFiles(_media.Combine(folder))
            .Select(path => Path.GetFileName(path))
            .Order(StringComparer.Ordinal)];
    }
}
