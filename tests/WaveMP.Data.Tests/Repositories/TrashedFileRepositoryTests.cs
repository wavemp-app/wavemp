using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class TrashedFileRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _time = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_trashed_files";

    [SetUp]
    public async Task ClearTrashedFilesAsync()
    {
        await CreateDbContext().TrashedFiles.ExecuteDeleteAsync();
    }

    [Test]
    public async Task AddAsync_Entries_SavesThemWithoutTrackingThem()
    {
        TrashedFile file = Entry("Band/Song.mp3", 3, _time);
        await using WaveMpDbContext dbContext = CreateDbContext();

        await new TrashedFileRepository(dbContext).AddAsync([file]);

        dbContext.ChangeTracker.Entries().Should().BeEmpty();
        (await CreateDbContext().TrashedFiles.SingleAsync()).Should().BeEquivalentTo(file);
    }

    [Test]
    public async Task AddAsync_SameFileOfTheTrashTwice_SavesNeither()
    {
        TrashedFile first = Entry("Band/Song.mp3", 3, _time);
        TrashedFile second = Entry("Band/Other.mp3", 3, _time);
        second.TrashPath = first.TrashPath;

        Func<Task> add = () => new TrashedFileRepository(CreateDbContext()).AddAsync([first, second]);

        await add.Should().ThrowAsync<DbUpdateException>();
        (await CreateDbContext().TrashedFiles.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task ListAsync_ByTimeSizeOrPath_SortsAndPages()
    {
        TrashedFile old = Entry("B/old.mp3", 30, _time);
        TrashedFile newer = Entry("A/newer.mp3", 10, _time.AddHours(1));
        TrashedFile newest = Entry("C/newest.mp3", 20, _time.AddHours(2));
        await new TrashedFileRepository(CreateDbContext()).AddAsync([old, newer, newest]);
        TrashedFileRepository repository = new(CreateDbContext());

        Page<TrashedFile> byTime = await repository.ListAsync(new TrashedFileListQuery(0, 2));
        Page<TrashedFile> secondPage = await repository.ListAsync(new TrashedFileListQuery(2, 2));
        Page<TrashedFile> bySize = await repository.ListAsync(
            new TrashedFileListQuery(0, 10, TrashedFileSortField.Size, SortDirection.Asc));
        Page<TrashedFile> byPath = await repository.ListAsync(
            new TrashedFileListQuery(0, 10, TrashedFileSortField.Path, SortDirection.Desc));

        byTime.Total.Should().Be(3);
        byTime.Items.Select(file => file.Id).Should().Equal(newest.Id, newer.Id);
        secondPage.Items.Select(file => file.Id).Should().Equal(old.Id);
        bySize.Items.Select(file => file.Id).Should().Equal(newer.Id, newest.Id, old.Id);
        byPath.Items.Select(file => file.Id).Should().Equal(newest.Id, old.Id, newer.Id);
    }

    [Test]
    public async Task SummarizeAsync_EmptyAndFilled_CountsAndAddsUpTheSizes()
    {
        TrashedFileRepository repository = new(CreateDbContext());
        (await repository.SummarizeAsync()).Should().Be(new TrashedFileSummary(0, 0));

        await repository.AddAsync([Entry("a.mp3", 3_000_000_000, _time), Entry("b.mp3", 5, _time)]);

        (await new TrashedFileRepository(CreateDbContext()).SummarizeAsync())
            .Should().Be(new TrashedFileSummary(2, 3_000_000_005));
    }

    [Test]
    public async Task ListAllAndRemoveAsync_Entries_OldestFirstAndRemovesOnlyTheGivenOnes()
    {
        TrashedFile newer = Entry("b.mp3", 1, _time.AddDays(1));
        TrashedFile older = Entry("a.mp3", 1, _time);
        await new TrashedFileRepository(CreateDbContext()).AddAsync([newer, older]);
        TrashedFileRepository repository = new(CreateDbContext());

        (await repository.ListAllAsync()).Select(file => file.Id).Should().Equal(older.Id, newer.Id);
        (await repository.RemoveAsync([older.Id, Guid.NewGuid()])).Should().Be(1);
        (await repository.RemoveAsync([])).Should().Be(0);
        (await repository.FindAsync(older.Id)).Should().BeNull();
        (await repository.FindAsync(newer.Id)).Should().BeEquivalentTo(newer);
    }

    private static TrashedFile Entry(string path, long size, DateTimeOffset trashedAt)
    {
        return new TrashedFile
        {
            Id = Guid.CreateVersion7(),
            SourceId = MediaSource.DefaultId,
            OriginalPath = path,
            TrashPath = $"20261216T100000Z-{Guid.NewGuid():N}"[..25] + "/" + path,
            Size = size,
            Reason = TrashReason.Replaced,
            TrashedAt = trashedAt,
        };
    }
}
