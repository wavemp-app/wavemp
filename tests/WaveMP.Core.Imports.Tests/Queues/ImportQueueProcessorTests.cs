using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.Imports.Queues;
using WaveMP.Core.Imports.Tests.Databases;
using WaveMP.Data.Entities;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Imports.Tests.Queues;

/// <summary>
/// The queue of the import pipeline: the order of the waiting imports and the clean-up of uploads that never ended
/// and of old results.
/// </summary>
[TestFixture]
public class ImportQueueProcessorTests : ImportDatabaseTestBase
{
    protected override string DatabaseName => "wavemp_tests_imports_queue";

    [Test]
    public async Task ProcessNextAsync_WaitingImports_ProcessesTheInterruptedOneFirstThenTheOldest()
    {
        ImportItem first = await StageAudioAsync("first.mp3", new TestTags { Title = "First" });
        Now = Now.AddMinutes(1);
        ImportItem second = await StageAudioAsync("second.mp3", new TestTags { Title = "Second" });
        Now = Now.AddMinutes(1);
        ImportItem interrupted = await StageAudioAsync("third.mp3", new TestTags { Title = "Third" });
        interrupted.Status = ImportStatus.Processing;
        interrupted.Stage = ImportStage.Checking;
        await UpdateAsync(interrupted);
        List<Guid> order = [];
        await Notifier.ImportChangedAsync(
            Arg.Do<ImportItem>(changed =>
            {
                if (changed.Status == ImportStatus.Imported)
                {
                    order.Add(changed.Id);
                }
            }),
            Arg.Any<CancellationToken>());

        List<bool> processed = [];
        for (int round = 0; round < 4; round++)
        {
            processed.Add(await InScopeAsync(services =>
                services.GetRequiredService<IImportQueueProcessor>().ProcessNextAsync()));
        }

        processed.Should().Equal(true, true, true, false);
        order.Should().Equal(interrupted.Id, first.Id, second.Id);
    }

    [Test]
    public async Task CleanUpAsync_UploadWithoutPartsForADay_FailsItAndDeletesTheReceivedBytes()
    {
        ImportItem stale = await StageAsync("stale.mp3", path => File.WriteAllBytesAsync(path, [1, 2]), size: 10);
        stale.Status = ImportStatus.Uploading;
        await UpdateAsync(stale);
        Now = Now.AddHours(1);
        ImportItem fresh = await StageAsync("fresh.mp3", path => File.WriteAllBytesAsync(path, [1, 2]), size: 10);
        fresh.Status = ImportStatus.Uploading;
        await UpdateAsync(fresh);
        Now = Now.AddHours(24).AddMinutes(-30);

        await InScopeAsync(services => services.GetRequiredService<IImportQueueProcessor>().CleanUpAsync());

        ImportItem expired = (await FindAsync(stale.Id))!;
        expired.Status.Should().Be(ImportStatus.Failed);
        expired.ErrorCode.Should().Be(ImportErrorCode.UploadExpired);
        expired.CompletedAt.Should().Be(Now);
        File.Exists(Staging.PathOf(stale)).Should().BeFalse();
        (await FindAsync(fresh.Id))!.Status.Should().Be(ImportStatus.Uploading);
        File.Exists(Staging.PathOf(fresh)).Should().BeTrue();
        await Notifier.Received(1).ImportChangedAsync(
            Arg.Is<ImportItem>(changed => changed.Id == stale.Id),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task CleanUpAsync_ResultsOlderThanTheRetention_RemovesThem()
    {
        ImportItem old = await StageAudioAsync("old.mp3", tags: null);
        old.Status = ImportStatus.Imported;
        await UpdateAsync(old);
        Now = Now.AddDays(20);
        ImportItem recent = await StageAudioAsync("recent.mp3", tags: null);
        recent.Status = ImportStatus.Rejected;
        await UpdateAsync(recent);
        Now = Now.AddDays(11);

        await InScopeAsync(services => services.GetRequiredService<IImportQueueProcessor>().CleanUpAsync());

        (await FindAsync(old.Id)).Should().BeNull();
        (await FindAsync(recent.Id)).Should().NotBeNull();
    }
}
