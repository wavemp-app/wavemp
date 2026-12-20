using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Upgrades;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Settings.Stores;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Tests.Upgrades;

/// <summary>
/// The upgrade of the albums to one picture file each, with the library and the folders simulated.
/// </summary>
[TestFixture]
public class AlbumPictureUpgraderTests
{
    private static readonly byte[] _picture = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private ICoverRepository _covers = null!;
    private ICoverSourceReader _reader = null!;
    private ILibraryCoverService _library = null!;
    private ISettingsStore _store = null!;
    private PictureUpgradeState _state = null!;
    private AlbumPictureUpgrader _upgrader = null!;

    [SetUp]
    public void SetUp()
    {
        _covers = Substitute.For<ICoverRepository>();
        _reader = Substitute.For<ICoverSourceReader>();
        _reader.OpenAsync(Arg.Any<CoverCandidateRow>(), Arg.Any<CancellationToken>())
            .Returns(call => new CoverImage(
                new MemoryStream(_picture),
                "image/jpeg",
                call.Arg<CoverCandidateRow>().CoverId,
                DateTimeOffset.UnixEpoch));
        _library = Substitute.For<ILibraryCoverService>();
        _library.AddAsync(Arg.Any<LibraryCoverOwner>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder));
        _state = new PictureUpgradeState();
        _store = Substitute.For<ISettingsStore>();
        _store.GetAsync<PictureUpgradeState>(PictureUpgradeState.Key, Arg.Any<CancellationToken>())
            .Returns(_ => _state);
        _store.SaveAsync(PictureUpgradeState.Key, Arg.Any<PictureUpgradeState>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _state = call.ArgAt<PictureUpgradeState>(1);
                return Task.CompletedTask;
            });
        _upgrader = new AlbumPictureUpgrader(
            _covers,
            _reader,
            _library,
            _store,
            NullLogger<AlbumPictureUpgrader>.Instance);
    }

    [Test]
    public async Task RunAsync_AlbumsOfEveryCase_GivesEachWithoutAFixedNameItsPictureOnce()
    {
        var oldName = Guid.NewGuid();
        var fixedName = Guid.NewGuid();
        var embedded = Guid.NewGuid();
        var songPictureOnly = Guid.NewGuid();
        Albums(oldName, fixedName, embedded, songPictureOnly);
        CoverCandidateRow folder = AlbumFile(oldName, "Band/Old/folder.jpg");
        CoverCandidateRow inSong = Embedded(embedded);
        Candidates(
            folder,
            AlbumFile(fixedName, "Band/Fixed/cover.jpg"),
            AlbumFile(fixedName, "Band/Fixed/folder.jpg") with { IsPrimary = false },
            inSong,
            Embedded(songPictureOnly) with { Source = CoverSource.File, RelativePath = "Band/Songs/Song.jpg" });

        await _upgrader.RunAsync();

        await _library.Received(1).AddAsync(
            LibraryCoverOwner.Album(oldName),
            Arg.Any<byte[]>(),
            Arg.Any<CancellationToken>());
        await _library.Received(1).AddAsync(
            LibraryCoverOwner.Album(embedded),
            Arg.Is<byte[]>(picture => picture.SequenceEqual(_picture)),
            Arg.Any<CancellationToken>());
        _library.ReceivedCalls().Should().HaveCount(2);
        await _reader.Received(1).OpenAsync(folder, Arg.Any<CancellationToken>());
        await _reader.Received(1).OpenAsync(inSong, Arg.Any<CancellationToken>());
        _state.AlbumsDone.Should().BeTrue();

        _library.ClearReceivedCalls();
        await _upgrader.RunAsync();

        _library.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task RunAsync_PictureUnreadableOrNotWritten_FinishesAndLeavesThePlaceholder()
    {
        var unreadable = Guid.NewGuid();
        var taken = Guid.NewGuid();
        Albums(unreadable, taken);
        CoverCandidateRow gone = AlbumFile(unreadable, "Band/Gone/folder.jpg");
        Candidates(gone, AlbumFile(taken, "Band/Taken/front.jpg"));
        _reader.OpenAsync(gone, Arg.Any<CancellationToken>()).Returns((CoverImage?)null);
        _library.AddAsync(LibraryCoverOwner.Album(taken), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.NameTaken));

        await _upgrader.RunAsync();

        await _library.DidNotReceive().AddAsync(
            LibraryCoverOwner.Album(unreadable),
            Arg.Any<byte[]>(),
            Arg.Any<CancellationToken>());
        _state.AlbumsDone.Should().BeTrue();
    }

    [Test]
    public async Task RunAsync_ManyAlbums_ReadsThemInBatches()
    {
        Guid[] albums = [.. Enumerable.Range(0, AlbumPictureUpgrader.BatchSize + 1).Select(_ => Guid.NewGuid())];
        Albums(albums);
        _covers.GetAlbumBatchCandidatesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => (IReadOnlyList<CoverCandidateRow>)
                [.. call.Arg<IReadOnlyCollection<Guid>>().Select(album => AlbumFile(album, "folder.jpg"))]);

        await _upgrader.RunAsync();

        await _covers.Received(2).GetAlbumBatchCandidatesAsync(
            Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<CancellationToken>());
        await _library.Received(albums.Length).AddAsync(
            Arg.Any<LibraryCoverOwner>(),
            Arg.Any<byte[]>(),
            Arg.Any<CancellationToken>());
    }

    private void Albums(params Guid[] albums)
    {
        _covers.ListAlbumIdsWithCoversAsync(Arg.Any<CancellationToken>()).Returns(albums);
    }

    private void Candidates(params CoverCandidateRow[] candidates)
    {
        _covers.GetAlbumBatchCandidatesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(candidates);
    }

    private static CoverCandidateRow AlbumFile(Guid albumId, string path)
    {
        return new CoverCandidateRow(
            Guid.NewGuid(),
            Guid.NewGuid(),
            albumId,
            null,
            null,
            null,
            null,
            null,
            true,
            CoverSource.File,
            Guid.NewGuid(),
            path,
            "image/jpeg",
            1000,
            DateTimeOffset.UnixEpoch);
    }

    private static CoverCandidateRow Embedded(Guid albumId)
    {
        return new CoverCandidateRow(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            albumId,
            1,
            1,
            "Song",
            true,
            CoverSource.Embedded,
            Guid.NewGuid(),
            "Band/Songs/Song.mp3",
            "image/jpeg",
            5000,
            DateTimeOffset.UnixEpoch);
    }
}
