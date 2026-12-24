using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.Imports.Queues;
using WaveMP.Core.Imports.Services;
using WaveMP.Core.Imports.Tests.Databases;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Imports.Tests.Services;

/// <summary>
/// Uploads into the import pipeline: whole files and files in parts, with their limits and the visibility of the
/// imports.
/// </summary>
[TestFixture]
public class ImportServiceTests : ImportDatabaseTestBase
{
    private Guid _userId;
    private Guid _otherId;
    private ImportViewer _owner = null!;

    protected override string DatabaseName => "wavemp_tests_imports_service";

    [SetUp]
    public async Task SetUpUsersAsync()
    {
        _userId = await AddUserAsync();
        _otherId = await AddUserAsync();
        _owner = new ImportViewer(_userId, IsAdmin: false);
    }

    [Test]
    public async Task StartUploadAsync_AudioFile_CreatesAnImportThatWaitsForItsParts()
    {
        ImportStartResult result = await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.flac", 10));

        result.Status.Should().Be(ImportStartStatus.Started);
        ImportItem item = (await FindAsync(result.Item!.Id))!;
        item.Status.Should().Be(ImportStatus.Uploading);
        item.Kind.Should().Be(MediaFileKind.Audio);
        item.Size.Should().Be(10);
        item.ReceivedBytes.Should().Be(0);
        item.Origin.Should().Be(ImportOrigin.Upload);
    }

    [TestCase("notes.txt", ImportStartStatus.UnsupportedFormat)]
    [TestCase("cover.jpg", ImportStartStatus.UnsupportedFormat)]
    [TestCase("Song", ImportStartStatus.UnsupportedFormat)]
    [TestCase("  ", ImportStartStatus.InvalidFileName)]
    public async Task StartUploadAsync_FileThatIsNoAudioOrVideo_IsRefused(string fileName, ImportStartStatus status)
    {
        ImportStartResult result = await ServiceAsync(service => service.StartUploadAsync(_userId, fileName, 10));

        result.Status.Should().Be(status);
        result.Item.Should().BeNull();
    }

    [Test]
    public async Task StartUploadAsync_FileLargerThanTheLimit_IsRefused()
    {
        ImportStartResult result = await ServiceAsync(
            service => service.StartUploadAsync(_userId, "Movie.mkv", 51L * 1024 * 1024 * 1024));

        result.Status.Should().Be(ImportStartStatus.TooLarge);
    }

    [Test]
    public async Task AppendAsync_PartsInOrder_CompletesTheFileAndWakesThePipeline()
    {
        byte[] content = [.. Enumerable.Range(0, 10).Select(value => (byte)value)];
        ImportItem item = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.mp3", 10))).Item!;

        ImportAppendResult first = await AppendAsync(item.Id, 0, content[..6]);
        ImportAppendResult second = await AppendAsync(item.Id, 6, content[6..]);

        first.Status.Should().Be(ImportAppendStatus.Appended);
        first.Item!.ReceivedBytes.Should().Be(6);
        first.Item.Status.Should().Be(ImportStatus.Uploading);
        second.Item!.Status.Should().Be(ImportStatus.Queued);
        (await File.ReadAllBytesAsync(Staging.PathOf(item))).Should().Equal(content);
        (await Services.GetRequiredService<ImportSignal>().WaitAsync(TimeSpan.Zero, CancellationToken.None))
            .Should().BeTrue();
        await Notifier.Received().ImportChangedAsync(
            Arg.Is<ImportItem>(changed => changed.Id == item.Id && changed.Status == ImportStatus.Queued),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AppendAsync_PartAtTheWrongOffset_IsRefusedAndTellsTheReceivedBytes()
    {
        ImportItem item = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.mp3", 10))).Item!;
        await AppendAsync(item.Id, 0, [1, 2, 3]);

        ImportAppendResult result = await AppendAsync(item.Id, 5, [4, 5]);

        result.Status.Should().Be(ImportAppendStatus.OffsetMismatch);
        result.Item!.ReceivedBytes.Should().Be(3);
    }

    [Test]
    public async Task AppendAsync_PartSentAgainAfterAnInterruption_ReplacesTheBytesFromItsOffset()
    {
        ImportItem item = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.mp3", 4))).Item!;
        await AppendAsync(item.Id, 0, [1, 2]);
        // An interrupted part left bytes behind that were never counted.
        await using (FileStream file = new(Staging.PathOf(item), FileMode.Append))
        {
            file.Write([9, 9, 9]);
        }

        ImportAppendResult result = await AppendAsync(item.Id, 2, [3, 4]);

        result.Item!.Status.Should().Be(ImportStatus.Queued);
        (await File.ReadAllBytesAsync(Staging.PathOf(item))).Should().Equal(1, 2, 3, 4);
    }

    [Test]
    public async Task AppendAsync_PartBeyondTheSize_IsRefusedAndKeepsTheReceivedBytes()
    {
        ImportItem item = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.mp3", 4))).Item!;
        await AppendAsync(item.Id, 0, [1, 2]);

        ImportAppendResult result = await AppendAsync(item.Id, 2, [3, 4, 5]);

        result.Status.Should().Be(ImportAppendStatus.TooLarge);
        (await FindAsync(item.Id))!.ReceivedBytes.Should().Be(2);
        (await File.ReadAllBytesAsync(Staging.PathOf(item))).Should().Equal(1, 2);
    }

    [Test]
    public async Task AppendAsync_CompleteImport_TakesNoMoreParts()
    {
        ImportItem item = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.mp3", 2))).Item!;
        await AppendAsync(item.Id, 0, [1, 2]);

        ImportAppendResult result = await AppendAsync(item.Id, 2, [3]);

        result.Status.Should().Be(ImportAppendStatus.NotUploading);
    }

    [Test]
    public async Task AppendAsync_ReceivedBytesGone_FailsTheUpload()
    {
        ImportItem item = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.mp3", 4))).Item!;
        await AppendAsync(item.Id, 0, [1, 2]);
        File.Delete(Staging.PathOf(item));

        ImportAppendResult result = await AppendAsync(item.Id, 2, [3, 4]);

        result.Status.Should().Be(ImportAppendStatus.NotUploading);
        ImportItem failed = (await FindAsync(item.Id))!;
        failed.Status.Should().Be(ImportStatus.Failed);
        failed.ErrorCode.Should().Be(ImportErrorCode.FileMissing);
    }

    [Test]
    public async Task AppendAsync_ImportOfAnotherProfile_IsNotFound()
    {
        ImportItem item = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.mp3", 2))).Item!;

        ImportAppendResult result = await ServiceAsync(service => service.AppendAsync(
            item.Id,
            new ImportViewer(_otherId, IsAdmin: false),
            0,
            new MemoryStream([1, 2])));

        result.Status.Should().Be(ImportAppendStatus.NotFound);
    }

    [Test]
    public async Task UploadFileAsync_WholeAudioFile_WaitsForThePipeline()
    {
        ImportItem item = await ServiceAsync(
            service => service.UploadFileAsync(_userId, "folder\\Song.ogg", new MemoryStream([1, 2, 3])));

        item.Status.Should().Be(ImportStatus.Queued);
        item.FileName.Should().Be("Song.ogg");
        item.Size.Should().Be(3);
        item.ReceivedBytes.Should().Be(3);
        (await File.ReadAllBytesAsync(Staging.PathOf(item))).Should().Equal(1, 2, 3);
    }

    [Test]
    public async Task UploadFileAsync_FileThatIsNoAudioOrVideo_IsRejectedAtOnceWithoutKeepingIt()
    {
        ImportItem item = await ServiceAsync(
            service => service.UploadFileAsync(_userId, "readme.txt", new MemoryStream([1, 2, 3])));

        item.Status.Should().Be(ImportStatus.Rejected);
        item.ErrorCode.Should().Be(ImportErrorCode.UnsupportedFormat);
        File.Exists(Staging.PathOf(item)).Should().BeFalse();
        (await FindAsync(item.Id))!.Status.Should().Be(ImportStatus.Rejected);
    }

    [Test]
    public async Task ListAsync_AdminAndProfile_SeeAllOrTheirOwnImports()
    {
        var adminId = Guid.NewGuid();
        ImportItem own = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Own.mp3", 2))).Item!;
        ImportItem other = (await ServiceAsync(
            service => service.StartUploadAsync(_otherId, "Other.mp3", 2))).Item!;

        Page<ImportItem> profile = await ServiceAsync(service => service.ListAsync(_owner, 0, 10, false, []));
        Page<ImportItem> imported = await ServiceAsync(
            service => service.ListAsync(_owner, 0, 10, false, [ImportStatus.Imported]));
        Page<ImportItem> admin = await ServiceAsync(
            service => service.ListAsync(new ImportViewer(adminId, IsAdmin: true), 0, 10, false, []));
        Page<ImportItem> adminOwn = await ServiceAsync(
            service => service.ListAsync(new ImportViewer(adminId, IsAdmin: true), 0, 10, true, []));

        profile.Items.Select(item => item.Id).Should().Equal(own.Id);
        imported.Items.Should().BeEmpty();
        admin.Items.Select(item => item.Id).Should().BeEquivalentTo([own.Id, other.Id]);
        adminOwn.Items.Should().BeEmpty();
    }

    [Test]
    public async Task RemoveAsync_UnfinishedUpload_CancelsItAndDeletesTheReceivedBytes()
    {
        ImportItem item = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.mp3", 4))).Item!;
        await AppendAsync(item.Id, 0, [1, 2]);

        ImportRemoveStatus status = await ServiceAsync(service => service.RemoveAsync(item.Id, Admin()));

        status.Should().Be(ImportRemoveStatus.Removed);
        File.Exists(Staging.PathOf(item)).Should().BeFalse();
        (await FindAsync(item.Id)).Should().BeNull();
    }

    [Test]
    public async Task RemoveAsync_ImportInTheWorks_IsRefused()
    {
        ImportItem item = await StageAudioAsync("Song.mp3", tags: null);
        item.Status = ImportStatus.Processing;
        await UpdateAsync(item);

        ImportRemoveStatus status = await ServiceAsync(service => service.RemoveAsync(item.Id, Admin()));

        status.Should().Be(ImportRemoveStatus.InProgress);
        File.Exists(Staging.PathOf(item)).Should().BeTrue();
    }

    [Test]
    public async Task RemoveAsync_TrackOfARippedCd_IsRefusedWhileHandedOverAndRemovedWithItsFileWhenWaiting()
    {
        ImportItem item = await StageAudioAsync("01 Song.flac", tags: null, AudioFormat.Flac);
        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.ImportItems
                .Where(entry => entry.Id == item.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(entry => entry.Origin, ImportOrigin.Cd));
        }

        item.Status = ImportStatus.Uploading;
        await UpdateAsync(item);

        ImportRemoveStatus handedOver = await ServiceAsync(service => service.RemoveAsync(item.Id, Admin()));
        item.Status = ImportStatus.Queued;
        await UpdateAsync(item);
        ImportRemoveStatus waiting = await ServiceAsync(service => service.RemoveAsync(item.Id, Admin()));

        handedOver.Should().Be(ImportRemoveStatus.InProgress);
        waiting.Should().Be(ImportRemoveStatus.Removed);
        File.Exists(Staging.PathOf(item)).Should().BeFalse();
        (await FindAsync(item.Id)).Should().BeNull();
    }

    [Test]
    public async Task GetAsync_ImportOfAnotherProfile_IsNull()
    {
        ImportItem item = (await ServiceAsync(service => service.StartUploadAsync(_userId, "Song.mp3", 2))).Item!;

        (await ServiceAsync(service => service.GetAsync(item.Id, _owner with { UserId = _otherId })))
            .Should().BeNull();
        (await ServiceAsync(service => service.GetAsync(item.Id, Admin()))).Should().NotBeNull();
    }

    private static ImportViewer Admin()
    {
        return new ImportViewer(Guid.NewGuid(), IsAdmin: true);
    }

    private Task<ImportAppendResult> AppendAsync(Guid id, long offset, byte[] content)
    {
        return ServiceAsync(service => service.AppendAsync(id, Admin(), offset, new MemoryStream(content)));
    }

    private Task<T> ServiceAsync<T>(Func<IImportService, Task<T>> action)
    {
        return InScopeAsync(services => action(services.GetRequiredService<IImportService>()));
    }
}
