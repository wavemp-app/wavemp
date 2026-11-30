using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.OnlineMetadata.Covers;

namespace WaveMP.Core.OnlineMetadata.Tests.Covers;

/// <summary>
/// Covers of the online search are stored like every cover an admin sets.
/// </summary>
[TestFixture]
public class OnlineCoverWriterTests
{
    private static readonly byte[] _jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 0, 1];
    private static readonly Guid _releaseId = Guid.NewGuid();

    private ILibraryCoverService _covers = null!;
    private OnlineCoverWriter _writer = null!;

    [SetUp]
    public void SetUp()
    {
        _covers = Substitute.For<ILibraryCoverService>();
        _writer = new OnlineCoverWriter(_covers);
    }

    [Test]
    public async Task SaveAsync_AlbumCover_IsSavedForTheAlbumWithItsRelease()
    {
        var albumId = Guid.NewGuid();
        _covers.UploadAsync(LibraryCoverOwner.Album(albumId), _jpeg, _releaseId, Arg.Any<CancellationToken>())
            .Returns(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder));

        CoverSaveOutcome outcome = await _writer.SaveAsync(CoverTarget.ForAlbum(albumId), _jpeg, _releaseId);

        outcome.Should().Be(CoverSaveOutcome.MediaFolder);
    }

    [Test]
    public async Task SaveAsync_SongCover_IsSavedForTheSong()
    {
        var trackId = Guid.NewGuid();
        _covers.UploadAsync(LibraryCoverOwner.Track(trackId), _jpeg, _releaseId, Arg.Any<CancellationToken>())
            .Returns(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.DataFolder));

        CoverSaveOutcome outcome = await _writer.SaveAsync(
            new CoverTarget(null, trackId, Guid.NewGuid(), "Band/Album", "Song"),
            _jpeg,
            _releaseId);

        outcome.Should().Be(CoverSaveOutcome.DataFolder);
    }

    [Test]
    public async Task SaveAsync_NotSaved_IsReported()
    {
        _covers.UploadAsync(
                Arg.Any<LibraryCoverOwner>(),
                Arg.Any<ReadOnlyMemory<byte>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(LibraryCoverSaveResult.Failed(LibraryCoverSaveStatus.Unavailable));

        (await _writer.SaveAsync(CoverTarget.ForAlbum(Guid.NewGuid()), _jpeg, _releaseId))
            .Should().Be(CoverSaveOutcome.NotSaved);
    }
}
