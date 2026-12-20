using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.ArtistPictures.Pictures;
using WaveMP.Core.ArtistPictures.Stores;
using WaveMP.Core.Caching.Covers;
using WaveMP.Core.Images.Upgrades;
using WaveMP.Core.Images.Versions;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Settings.Stores;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ArtistPictures.Tests.Pictures;

[TestFixture]
public class ArtistPictureServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 24, 9, 30, 15, TimeSpan.FromHours(1));
    private static readonly DateTimeOffset _stored = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _artistId = Guid.NewGuid();
    private readonly ArtistLocalPictureRow _local = new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "Band/artist.jpg",
        4096,
        new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly ArtistStoredPictureRow _uploaded = new(Guid.NewGuid(), _stored);
    private readonly ArtistStoredPictureRow _online = new(Guid.NewGuid(), _stored.AddDays(1));

    private IArtistPictureRepository _repository = null!;
    private IArtistPictureStore _store = null!;
    private IArtistPictureFolders _folders = null!;
    private IPictureVersions _versions = null!;
    private ICoverImageCache _covers = null!;
    private ISettingsStore _settingsStore = null!;
    private PictureUpgradeState _upgrade = null!;
    private ArtistPictureService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IArtistPictureRepository>();
        _store = Substitute.For<IArtistPictureStore>();
        _folders = Substitute.For<IArtistPictureFolders>();
        _folders.UploadAsync(_artistId, Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>())
            .Returns(ArtistPictureFolderStatus.NoPlace);
        _folders.MoveAsync(Arg.Any<Guid>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(ArtistPictureFolderStatus.NoPlace);
        _versions = Substitute.For<IPictureVersions>();
        _covers = Substitute.For<ICoverImageCache>();
        _upgrade = new PictureUpgradeState();
        _settingsStore = Substitute.For<ISettingsStore>();
        _settingsStore.GetAsync<PictureUpgradeState>(PictureUpgradeState.Key, Arg.Any<CancellationToken>())
            .Returns(_ => _upgrade);
        _repository.ListArtistIdsWithLocalPictureAsync(Arg.Any<CancellationToken>()).Returns([]);
        _repository.ListArtistIdsWithAsync(Arg.Any<ArtistPictureKind>(), Arg.Any<CancellationToken>()).Returns([]);
        TimeProvider timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(_now.AddTicks(7));
        _service = new ArtistPictureService(
            _repository,
            _store,
            _folders,
            _versions,
            _covers,
            _settingsStore,
            timeProvider,
            NullLogger<ArtistPictureService>.Instance);
    }

    [Test]
    public async Task GetShownAsync_UnknownArtist_ReturnsOwnerNotFound()
    {
        CoverDeliveryResult result = await _service.GetShownAsync(_artistId, 300);

        result.Should().Be(CoverDeliveryResult.OwnerNotFound);
    }

    [Test]
    public async Task GetShownAsync_PictureInTheArtistFolder_DeliversItThroughTheCoverCache()
    {
        GivenSources(_local, _uploaded, _online);
        CoverDelivery scaled = new(Stream.Null, "image/webp", "scaled", _local.ModifiedAt);
        _covers.DeliverAsync(Arg.Any<IReadOnlyList<CoverCandidateRow>>(), 300, Arg.Any<CancellationToken>())
            .Returns(scaled);

        CoverDeliveryResult result = await _service.GetShownAsync(_artistId, 300);

        result.Should().Be(CoverDeliveryResult.Found(scaled));
        await _covers.Received(1).DeliverAsync(
            Arg.Is<IReadOnlyList<CoverCandidateRow>>(candidates => candidates.Count == 1
                && candidates[0].MediaFileId == _local.MediaFileId
                && candidates[0].Source == CoverSource.File
                && candidates[0].SourceId == _local.SourceId
                && candidates[0].RelativePath == _local.RelativePath
                && candidates[0].Size == _local.Size
                && candidates[0].ModifiedAt == _local.ModifiedAt),
            300,
            Arg.Any<CancellationToken>());
        _store.DidNotReceiveWithAnyArgs().Open(default, default);
    }

    [Test]
    public async Task GetShownAsync_WithoutSize_AsksForTheLargeSize()
    {
        GivenSources(_local, null, null);

        await _service.GetShownAsync(_artistId, null);

        await _covers.Received(1).DeliverAsync(
            Arg.Any<IReadOnlyList<CoverCandidateRow>>(),
            CoverSizes.Large,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetShownAsync_UnreadablePictureInTheArtistFolder_DeliversTheUploadedPicture()
    {
        GivenSources(_local, _uploaded, _online);
        _store.Open(_uploaded.Id, 300).Returns(new MemoryStream([1, 2, 3]));

        CoverDeliveryResult result = await _service.GetShownAsync(_artistId, 200);

        result.Status.Should().Be(CoverStatus.Found);
        result.Delivery!.ETag.Should().Be($"u-{_uploaded.Id:N}-300");
        result.Delivery.ContentType.Should().Be("image/webp");
        result.Delivery.LastModified.Should().Be(_uploaded.CreatedAt);
    }

    [Test]
    public async Task GetShownAsync_OnlyOnline_DeliversTheOnlinePicture()
    {
        GivenSources(null, null, _online);
        _store.Open(_online.Id, 1000).Returns(new MemoryStream([1]));

        CoverDeliveryResult result = await _service.GetShownAsync(_artistId, 1500);

        result.Delivery!.ETag.Should().Be($"o-{_online.Id:N}-1000");
        await _covers.DidNotReceiveWithAnyArgs().DeliverAsync(default!, default);
    }

    [Test]
    public async Task GetShownAsync_UploadedFilesMissing_DeliversTheOnlinePicture()
    {
        GivenSources(null, _uploaded, _online);
        _store.Open(_online.Id, 96).Returns(new MemoryStream([1]));

        CoverDeliveryResult result = await _service.GetShownAsync(_artistId, 96);

        result.Delivery!.ETag.Should().Be($"o-{_online.Id:N}-96");
    }

    [Test]
    public async Task GetShownAsync_NoPicture_ReturnsNotFound()
    {
        GivenSources(null, null, null);

        CoverDeliveryResult result = await _service.GetShownAsync(_artistId, 96);

        result.Should().Be(CoverDeliveryResult.NotFound);
    }

    [Test]
    public async Task GetStoredAsync_UploadedHiddenByTheArtistFolder_DeliversTheUploadedPicture()
    {
        GivenSources(_local, _uploaded, _online);
        _store.Open(_uploaded.Id, 1000).Returns(new MemoryStream([1]));

        CoverDeliveryResult result = await _service.GetStoredAsync(_artistId, ArtistPictureKind.Uploaded, null);

        result.Delivery!.ETag.Should().Be($"u-{_uploaded.Id:N}-1000");
        await _covers.DidNotReceiveWithAnyArgs().DeliverAsync(default!, default);
    }

    [Test]
    public async Task GetStoredAsync_NoneOfTheKind_ReturnsNotFound()
    {
        GivenSources(_local, _uploaded, null);

        (await _service.GetStoredAsync(_artistId, ArtistPictureKind.Online, 96))
            .Should().Be(CoverDeliveryResult.NotFound);
        (await _service.GetStoredAsync(Guid.NewGuid(), ArtistPictureKind.Online, 96))
            .Should().Be(CoverDeliveryResult.OwnerNotFound);
    }

    [Test]
    public async Task UploadAsync_Saved_StoresThePictureAndRemovesTheReplacedFiles()
    {
        GivenSources(null, _uploaded, null);
        Guid storedId = Guid.Empty;
        _store.SaveAsync(Arg.Do<Guid>(id => storedId = id), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureSaveResult(ArtistPictureSaveStatus.Saved, 640, 640));
        ArtistPicture? replaced = null;
        _repository.ReplaceAsync(Arg.Do<ArtistPicture>(picture => replaced = picture), Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureReplacement(true, [_uploaded.Id]));

        ArtistPictureUploadStatus status = await _service.UploadAsync(_artistId, Stream.Null);

        status.Should().Be(ArtistPictureUploadStatus.Saved);
        replaced.Should().BeEquivalentTo(new
        {
            Id = storedId,
            ArtistId = _artistId,
            Kind = ArtistPictureKind.Uploaded,
            CreatedAt = new DateTimeOffset(_now.UtcDateTime, TimeSpan.Zero),
            Width = 640,
            Height = 640,
            Provider = (ArtistPictureProvider?)null,
        });
        storedId.Should().NotBe(_uploaded.Id);
        _store.Received(1).Delete(_uploaded.Id);
        _store.DidNotReceive().Delete(storedId);
    }

    [TestCase(ArtistPictureSaveStatus.UnsupportedFormat, ArtistPictureUploadStatus.UnsupportedFormat)]
    [TestCase(ArtistPictureSaveStatus.Unreadable, ArtistPictureUploadStatus.Unreadable)]
    [TestCase(ArtistPictureSaveStatus.Unavailable, ArtistPictureUploadStatus.Unavailable)]
    public async Task UploadAsync_NotSaved_ReturnsWhyAndKeepsTheEarlierPicture(
        ArtistPictureSaveStatus saved,
        ArtistPictureUploadStatus expected)
    {
        GivenSources(null, _uploaded, null);
        _store.SaveAsync(Arg.Any<Guid>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(ArtistPictureSaveResult.Failed(saved));

        ArtistPictureUploadStatus status = await _service.UploadAsync(_artistId, Stream.Null);

        status.Should().Be(expected);
        await _repository.DidNotReceiveWithAnyArgs().ReplaceAsync(default!);
        _store.DidNotReceiveWithAnyArgs().Delete(default);
    }

    [Test]
    public async Task UploadAsync_FolderOfTheArtist_WritesItThereAndRemovesTheUploadedPicture()
    {
        GivenSources(null, _uploaded, null);
        _folders.UploadAsync(_artistId, Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>())
            .Returns(ArtistPictureFolderStatus.Written);
        _repository.RemoveAsync(_artistId, ArtistPictureKind.Uploaded, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureRemoval(_uploaded.Id));
        await using MemoryStream upload = new([1, 2, 3]);

        ArtistPictureUploadStatus status = await _service.UploadAsync(_artistId, upload);

        status.Should().Be(ArtistPictureUploadStatus.Saved);
        await _folders.Received(1).UploadAsync(
            _artistId,
            Arg.Is<ReadOnlyMemory<byte>>(picture => picture.ToArray().SequenceEqual(new byte[] { 1, 2, 3 })),
            Arg.Any<CancellationToken>());
        await _store.DidNotReceiveWithAnyArgs().SaveAsync(default, default!);
        _store.Received(1).Delete(_uploaded.Id);
    }

    [TestCase(ArtistPictureFolderStatus.UnsupportedFormat, ArtistPictureUploadStatus.UnsupportedFormat)]
    [TestCase(ArtistPictureFolderStatus.Unreadable, ArtistPictureUploadStatus.Unreadable)]
    [TestCase(ArtistPictureFolderStatus.Unavailable, ArtistPictureUploadStatus.Unavailable)]
    [TestCase(ArtistPictureFolderStatus.BackupFailed, ArtistPictureUploadStatus.BackupFailed)]
    public async Task UploadAsync_InvalidPictureForTheFolder_ChangesNothing(
        ArtistPictureFolderStatus folder,
        ArtistPictureUploadStatus expected)
    {
        GivenSources(null, _uploaded, null);
        _folders.UploadAsync(_artistId, Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>())
            .Returns(folder);

        (await _service.UploadAsync(_artistId, Stream.Null)).Should().Be(expected);

        await _store.DidNotReceiveWithAnyArgs().SaveAsync(default, default!);
        await _repository.DidNotReceiveWithAnyArgs().RemoveAsync(default, default);
    }

    [Test]
    public async Task RestoreVersionAsync_EarlierPicture_WritesItUnchangedAndKeepsTheUploadedPicture()
    {
        var versionId = Guid.NewGuid();
        byte[] earlier = [0xFF, 0xD8, 0xFF, 4];
        _versions.ReadOfAsync(PictureOwner.Artist(_artistId), versionId, Arg.Any<CancellationToken>())
            .Returns(new PictureVersionRead(PictureVersionReadStatus.Found, earlier));
        _folders.RestoreAsync(_artistId, earlier, Arg.Any<CancellationToken>())
            .Returns(ArtistPictureFolderStatus.Written);

        ArtistPictureRestoreStatus status = await _service.RestoreVersionAsync(_artistId, versionId);

        status.Should().Be(ArtistPictureRestoreStatus.Restored);
        await _folders.Received(1).RestoreAsync(_artistId, earlier, Arg.Any<CancellationToken>());
        await _repository.DidNotReceiveWithAnyArgs().RemoveAsync(default, default);
        _store.DidNotReceiveWithAnyArgs().Delete(default);
    }

    [TestCase(PictureVersionReadStatus.OwnerNotFound, ArtistPictureRestoreStatus.ArtistNotFound)]
    [TestCase(PictureVersionReadStatus.NotFound, ArtistPictureRestoreStatus.VersionNotFound)]
    [TestCase(PictureVersionReadStatus.Damaged, ArtistPictureRestoreStatus.VersionDamaged)]
    public async Task RestoreVersionAsync_NoVersionToRestore_ChangesNothing(
        PictureVersionReadStatus read,
        ArtistPictureRestoreStatus expected)
    {
        var versionId = Guid.NewGuid();
        _versions.ReadOfAsync(PictureOwner.Artist(_artistId), versionId, Arg.Any<CancellationToken>())
            .Returns(new PictureVersionRead(read));

        (await _service.RestoreVersionAsync(_artistId, versionId)).Should().Be(expected);

        await _folders.DidNotReceiveWithAnyArgs().RestoreAsync(default, default!, default);
    }

    [TestCase(ArtistPictureFolderStatus.BackupFailed, ArtistPictureRestoreStatus.BackupFailed)]
    [TestCase(ArtistPictureFolderStatus.NoPlace, ArtistPictureRestoreStatus.Unavailable)]
    public async Task RestoreVersionAsync_FolderNotWritten_ReturnsWhy(
        ArtistPictureFolderStatus folder,
        ArtistPictureRestoreStatus expected)
    {
        var versionId = Guid.NewGuid();
        _versions.ReadOfAsync(PictureOwner.Artist(_artistId), versionId, Arg.Any<CancellationToken>())
            .Returns(new PictureVersionRead(PictureVersionReadStatus.Found, [1]));
        _folders.RestoreAsync(_artistId, Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(folder);

        (await _service.RestoreVersionAsync(_artistId, versionId)).Should().Be(expected);
    }

    [Test]
    public async Task MoveUploadedToFoldersAsync_ArtistWithoutPictureInItsFolder_MovesTheLargestStoredPicture()
    {
        var hidden = Guid.NewGuid();
        var missing = Guid.NewGuid();
        var stays = Guid.NewGuid();
        _repository.ListArtistIdsWithAsync(ArtistPictureKind.Uploaded, Arg.Any<CancellationToken>())
            .Returns([_artistId, hidden, missing, stays]);
        GivenSources(null, _uploaded, _online);
        _repository.FindSourcesAsync(hidden, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureSources(hidden, _local, _uploaded, null));
        ArtistStoredPictureRow gone = new(Guid.NewGuid(), _stored);
        _repository.FindSourcesAsync(missing, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureSources(missing, null, gone, null));
        ArtistStoredPictureRow kept = new(Guid.NewGuid(), _stored);
        _repository.FindSourcesAsync(stays, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureSources(stays, null, kept, null));
        _store.Open(_uploaded.Id, 1000).Returns(_ => new MemoryStream([7, 7]));
        _store.Open(kept.Id, 1000).Returns(_ => new MemoryStream([8]));
        _folders.MoveAsync(_artistId, Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(ArtistPictureFolderStatus.Written);
        _repository.RemoveAsync(_artistId, ArtistPictureKind.Uploaded, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureRemoval(_uploaded.Id));

        int moved = await _service.MoveUploadedToFoldersAsync();

        moved.Should().Be(1);
        await _folders.Received(1).MoveAsync(
            _artistId,
            Arg.Is<byte[]>(picture => picture.SequenceEqual(new byte[] { 7, 7 })),
            Arg.Any<CancellationToken>());
        await _folders.DidNotReceive().MoveAsync(hidden, Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        await _folders.DidNotReceive().MoveAsync(missing, Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        _store.Received(1).Delete(_uploaded.Id);
        _store.DidNotReceive().Delete(kept.Id);
        await _repository.DidNotReceive()
            .RemoveAsync(stays, Arg.Any<ArtistPictureKind>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UploadAsync_UnknownArtist_StoresNothing()
    {
        ArtistPictureUploadStatus status = await _service.UploadAsync(_artistId, Stream.Null);

        status.Should().Be(ArtistPictureUploadStatus.ArtistNotFound);
        await _store.DidNotReceiveWithAnyArgs().SaveAsync(default, default!);
    }

    [Test]
    public async Task UploadAsync_ArtistRemovedDuringTheUpload_RemovesTheNewFiles()
    {
        GivenSources(null, null, null);
        Guid storedId = Guid.Empty;
        _store.SaveAsync(Arg.Do<Guid>(id => storedId = id), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureSaveResult(ArtistPictureSaveStatus.Saved, 96, 96));
        _repository.ReplaceAsync(Arg.Any<ArtistPicture>(), Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureReplacement(false, []));

        ArtistPictureUploadStatus status = await _service.UploadAsync(_artistId, Stream.Null);

        status.Should().Be(ArtistPictureUploadStatus.ArtistNotFound);
        _store.Received(1).Delete(storedId);
    }

    [Test]
    public async Task RemoveAsync_StoredPicture_RemovesItsFiles()
    {
        _repository.RemoveAsync(_artistId, ArtistPictureKind.Online, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureRemoval(_online.Id));

        (await _service.RemoveAsync(_artistId, ArtistPictureKind.Online)).Should().BeTrue();

        _store.Received(1).Delete(_online.Id);
    }

    [Test]
    public async Task RemoveAsync_NoPictureOrNoArtist_RemovesNoFiles()
    {
        _repository.RemoveAsync(_artistId, ArtistPictureKind.Uploaded, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureRemoval(null));

        (await _service.RemoveAsync(_artistId, ArtistPictureKind.Uploaded)).Should().BeTrue();
        (await _service.RemoveAsync(Guid.NewGuid(), ArtistPictureKind.Uploaded)).Should().BeFalse();

        _store.DidNotReceiveWithAnyArgs().Delete(default);
    }

    [Test]
    public async Task RemoveOrphansAsync_FoldersWithoutPicture_RemovesOnlyThose()
    {
        var kept = Guid.NewGuid();
        var orphan = Guid.NewGuid();
        _store.ListPictureIds().Returns([kept, orphan]);
        _repository.ListExistingIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2),
                Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { kept });

        await _service.RemoveOrphansAsync();

        _store.Received(1).Delete(orphan);
        _store.DidNotReceive().Delete(kept);
    }

    [Test]
    public async Task RemoveOrphansAsync_EmptyStore_DoesNotAskTheDatabase()
    {
        _store.ListPictureIds().Returns([]);

        await _service.RemoveOrphansAsync();

        await _repository.DidNotReceiveWithAnyArgs().ListExistingIdsAsync(default!);
    }

    [Test]
    public async Task UploadAsync_FolderOfTheArtist_RemovesTheOnlinePictureAsWell()
    {
        GivenSources(null, null, _online);
        _folders.UploadAsync(_artistId, Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>())
            .Returns(ArtistPictureFolderStatus.Written);
        _repository.RemoveAsync(_artistId, ArtistPictureKind.Online, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureRemoval(_online.Id));

        (await _service.UploadAsync(_artistId, Stream.Null)).Should().Be(ArtistPictureUploadStatus.Saved);

        // Exactly one picture per artist: the online picture would only wait behind the new one.
        _store.Received(1).Delete(_online.Id);
    }

    [Test]
    public async Task UploadAsync_DataFolder_RemovesTheOnlinePicture()
    {
        GivenSources(null, null, _online);
        _store.SaveAsync(Arg.Any<Guid>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureSaveResult(ArtistPictureSaveStatus.Saved, 640, 640));
        _repository.ReplaceAsync(Arg.Any<ArtistPicture>(), Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureReplacement(true, []));
        _repository.RemoveAsync(_artistId, ArtistPictureKind.Online, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureRemoval(_online.Id));

        (await _service.UploadAsync(_artistId, Stream.Null)).Should().Be(ArtistPictureUploadStatus.Saved);

        _store.Received(1).Delete(_online.Id);
    }

    [Test]
    public async Task UpgradeToFixedNamesAsync_PictureFileWithAnEarlierName_CopiesItAsTheArtistPicture()
    {
        ArtistLocalPictureRow folder = _local with { RelativePath = "Band/folder.jpg" };
        _repository.ListArtistIdsWithLocalPictureAsync(Arg.Any<CancellationToken>()).Returns([_artistId]);
        GivenSources(folder, _uploaded, null);
        _covers.DeliverAsync(Arg.Any<IReadOnlyList<CoverCandidateRow>>(), null, Arg.Any<CancellationToken>())
            .Returns(new CoverDelivery(new MemoryStream([5, 6]), "image/jpeg", "etag", null));
        _folders.MoveAsync(_artistId, Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(ArtistPictureFolderStatus.Written);

        int upgraded = await _service.UpgradeToFixedNamesAsync();

        upgraded.Should().Be(1);
        await _covers.Received(1).DeliverAsync(
            Arg.Is<IReadOnlyList<CoverCandidateRow>>(list => list.Single().RelativePath == "Band/folder.jpg"),
            null,
            Arg.Any<CancellationToken>());
        await _folders.Received(1).MoveAsync(
            _artistId,
            Arg.Is<byte[]>(picture => picture.SequenceEqual(new byte[] { 5, 6 })),
            Arg.Any<CancellationToken>());
        _upgrade.ArtistsDone.Should().BeTrue();
        await _settingsStore.Received(1).SaveAsync(PictureUpgradeState.Key, _upgrade, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UpgradeToFixedNamesAsync_OnlyAnOnlinePicture_CopiesItIntoTheArtistFolder()
    {
        _repository.ListArtistIdsWithAsync(ArtistPictureKind.Online, Arg.Any<CancellationToken>())
            .Returns([_artistId]);
        GivenSources(null, null, _online);
        _store.Open(_online.Id, 1000).Returns(_ => new MemoryStream([9]));
        _folders.MoveAsync(_artistId, Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(ArtistPictureFolderStatus.Written);

        int upgraded = await _service.UpgradeToFixedNamesAsync();

        upgraded.Should().Be(1);
        await _folders.Received(1).MoveAsync(
            _artistId,
            Arg.Is<byte[]>(picture => picture.SequenceEqual(new byte[] { 9 })),
            Arg.Any<CancellationToken>());
        // The record of the online picture stays for its credit.
        await _repository.DidNotReceiveWithAnyArgs().RemoveAsync(default, default);
    }

    [Test]
    public async Task UpgradeToFixedNamesAsync_FixedNameAlready_ChangesNothing()
    {
        _repository.ListArtistIdsWithLocalPictureAsync(Arg.Any<CancellationToken>()).Returns([_artistId]);
        GivenSources(_local, null, _online);

        int upgraded = await _service.UpgradeToFixedNamesAsync();

        upgraded.Should().Be(0);
        await _folders.DidNotReceiveWithAnyArgs().MoveAsync(default, default!, default);
        _upgrade.ArtistsDone.Should().BeTrue();
    }

    [Test]
    public async Task UpgradeToFixedNamesAsync_Done_RunsNoMore()
    {
        _upgrade.ArtistsDone = true;
        _repository.ListArtistIdsWithLocalPictureAsync(Arg.Any<CancellationToken>()).Returns([_artistId]);

        int upgraded = await _service.UpgradeToFixedNamesAsync();

        upgraded.Should().Be(0);
        await _repository.DidNotReceiveWithAnyArgs().FindSourcesAsync(default, default);
        await _settingsStore.DidNotReceiveWithAnyArgs().SaveAsync<PictureUpgradeState>(default!, default!, default);
    }

    private void GivenSources(
        ArtistLocalPictureRow? local,
        ArtistStoredPictureRow? uploaded,
        ArtistStoredPictureRow? online)
    {
        _repository.FindSourcesAsync(_artistId, Arg.Any<CancellationToken>())
            .Returns(new ArtistPictureSources(_artistId, local, uploaded, online));
    }
}
