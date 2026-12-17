using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class ImportItemRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _time = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_import_items";

    [SetUp]
    public async Task ClearImportItemsAsync()
    {
        await CreateDbContext().ImportItems.ExecuteDeleteAsync();
    }

    [Test]
    public async Task AddAsync_Entry_SavesItWithoutTrackingIt()
    {
        ImportItem item = Item("Song.flac", ImportStatus.Uploading, _time);
        await using WaveMpDbContext dbContext = CreateDbContext();

        await new ImportItemRepository(dbContext).AddAsync(item);

        dbContext.ChangeTracker.Entries().Should().BeEmpty();
        (await new ImportItemRepository(CreateDbContext()).FindAsync(item.Id)).Should().BeEquivalentTo(item);
    }

    [Test]
    public async Task UpdateAsync_ChangedEntry_WritesAllValues()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        ImportItem item = Item("Song.flac", ImportStatus.Uploading, _time);
        await new ImportItemRepository(CreateDbContext()).AddAsync(item);
        item.ReceivedBytes = 1000;
        item.Status = ImportStatus.Imported;
        item.Stage = ImportStage.LookingUpMetadata;
        item.ErrorCode = ImportErrorCode.Unexpected;
        item.SourceId = MediaSource.DefaultId;
        item.TargetPath = "Band/Album/01 Song.flac";
        item.TrackId = library.Opening.Id;
        item.DuplicateTrackId = library.Closing.Id;
        item.LookupStatus = ImportLookupStatus.Matched;
        item.LookupScore = 93;
        item.LookupRecordingId = Guid.NewGuid();
        item.UpdatedAt = _time.AddMinutes(1);
        item.CompletedAt = _time.AddMinutes(1);

        bool updated = await new ImportItemRepository(CreateDbContext()).UpdateAsync(item);

        updated.Should().BeTrue();
        (await new ImportItemRepository(CreateDbContext()).FindAsync(item.Id)).Should().BeEquivalentTo(item);
    }

    [Test]
    public async Task UpdateAsync_RemovedEntry_ReturnsFalse()
    {
        ImportItem item = Item("Song.flac", ImportStatus.Uploading, _time);

        bool updated = await new ImportItemRepository(CreateDbContext()).UpdateAsync(item);

        updated.Should().BeFalse();
    }

    [Test]
    public async Task ListAsync_ByProfileAndStatus_ListsTheNewestFirst()
    {
        Guid userId = await AddUserAsync();
        ImportItem old = Item("old.mp3", ImportStatus.Imported, _time, userId);
        ImportItem newer = Item("newer.mp3", ImportStatus.Queued, _time.AddMinutes(1), userId);
        ImportItem other = Item("other.mp3", ImportStatus.Imported, _time.AddMinutes(2));
        ImportItemRepository repository = new(CreateDbContext());
        foreach (ImportItem item in new[] { old, newer, other })
        {
            await repository.AddAsync(item);
        }

        Page<ImportItem> all = await repository.ListAsync(new ImportItemListQuery(0, 10));
        Page<ImportItem> own = await repository.ListAsync(new ImportItemListQuery(0, 10, userId));
        Page<ImportItem> imported = await repository.ListAsync(
            new ImportItemListQuery(0, 10, Statuses: [ImportStatus.Imported]));
        Page<ImportItem> second = await repository.ListAsync(new ImportItemListQuery(1, 1));

        all.Items.Select(item => item.Id).Should().Equal(other.Id, newer.Id, old.Id);
        own.Items.Select(item => item.Id).Should().Equal(newer.Id, old.Id);
        imported.Items.Select(item => item.Id).Should().Equal(other.Id, old.Id);
        second.Total.Should().Be(3);
        second.Items.Select(item => item.Id).Should().Equal(newer.Id);
    }

    [Test]
    public async Task ListByStatusAsync_Statuses_ListsTheLongestUnchangedFirst()
    {
        ImportItem late = Item("late.mp3", ImportStatus.Queued, _time.AddMinutes(5));
        ImportItem early = Item("early.mp3", ImportStatus.Queued, _time);
        ImportItem uploading = Item("upload.mp3", ImportStatus.Uploading, _time.AddMinutes(-5));
        ImportItemRepository repository = new(CreateDbContext());
        foreach (ImportItem item in new[] { late, early, uploading })
        {
            await repository.AddAsync(item);
        }

        IReadOnlyList<ImportItem> queued = await repository.ListByStatusAsync([ImportStatus.Queued], 10);
        IReadOnlyList<ImportItem> first = await repository.ListByStatusAsync([ImportStatus.Queued], 1);

        queued.Select(item => item.Id).Should().Equal(early.Id, late.Id);
        first.Select(item => item.Id).Should().Equal(early.Id);
    }

    [Test]
    public async Task ListUnchangedSinceAsync_OldAndNewEntries_ListsOnlyTheOldOnes()
    {
        ImportItem stale = Item("stale.mp3", ImportStatus.Uploading, _time.AddDays(-2));
        ImportItem fresh = Item("fresh.mp3", ImportStatus.Uploading, _time);
        ImportItem finished = Item("done.mp3", ImportStatus.Imported, _time.AddDays(-2));
        ImportItemRepository repository = new(CreateDbContext());
        foreach (ImportItem item in new[] { stale, fresh, finished })
        {
            await repository.AddAsync(item);
        }

        IReadOnlyList<ImportItem> found = await repository.ListUnchangedSinceAsync(
            [ImportStatus.Uploading],
            _time.AddDays(-1));

        found.Select(item => item.Id).Should().Equal(stale.Id);
    }

    [Test]
    public async Task RemoveAsync_ExistingAndUnknownEntry_TellsWhetherItRemovedOne()
    {
        ImportItem item = Item("Song.flac", ImportStatus.Imported, _time);
        ImportItemRepository repository = new(CreateDbContext());
        await repository.AddAsync(item);

        (await repository.RemoveAsync(item.Id)).Should().BeTrue();
        (await repository.RemoveAsync(item.Id)).Should().BeFalse();
        (await repository.FindAsync(item.Id)).Should().BeNull();
    }

    [Test]
    public async Task RemovedTrackOrProfile_Always_KeepsTheEntryWithoutTheReference()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        Guid userId = await AddUserAsync();
        ImportItem item = Item("Song.flac", ImportStatus.Imported, _time, userId);
        item.TrackId = library.Opening.Id;
        item.DuplicateTrackId = library.Closing.Id;
        await new ImportItemRepository(CreateDbContext()).AddAsync(item);

        await CreateDbContext().Tracks
            .Where(track => track.Id == library.Opening.Id || track.Id == library.Closing.Id)
            .ExecuteDeleteAsync();
        await CreateDbContext().Users.Where(user => user.Id == userId).ExecuteDeleteAsync();

        ImportItem? kept = await new ImportItemRepository(CreateDbContext()).FindAsync(item.Id);
        kept!.TrackId.Should().BeNull();
        kept.DuplicateTrackId.Should().BeNull();
        kept.UserId.Should().BeNull();
    }

    [Test]
    public async Task FindSimilarTrackAsync_SameArtistAndTitle_FindsTheClosestDurationWithinTheTolerance()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        ImportItemRepository repository = new(CreateDbContext());
        var tolerance = TimeSpan.FromSeconds(5);

        Guid? close = await repository.FindSimilarTrackAsync(
            "alphaband",
            "opening",
            TimeSpan.FromMinutes(3).Add(TimeSpan.FromSeconds(4)),
            tolerance);
        Guid? far = await repository.FindSimilarTrackAsync(
            "alphaband",
            "opening",
            TimeSpan.FromMinutes(3).Add(TimeSpan.FromSeconds(6)),
            tolerance);
        Guid? otherArtist = await repository.FindSimilarTrackAsync(
            "betasinger",
            "opening",
            TimeSpan.FromMinutes(3),
            tolerance);

        close.Should().Be(library.Opening.Id);
        far.Should().BeNull();
        otherArtist.Should().BeNull();
    }

    [Test]
    public async Task FindTrackOfFileAsync_FileOfATrack_ReturnsItsTrack()
    {
        LibrarySeed seed = new();
        Track track = seed.Track("Song");
        seed.File("Band/Song.flac", MediaFileKind.Audio, track);
        seed.File("Band/cover.jpg", MediaFileKind.Image);
        await SaveAsync(seed);
        ImportItemRepository repository = new(CreateDbContext());

        (await repository.FindTrackOfFileAsync(MediaSource.DefaultId, "Band/Song.flac")).Should().Be(track.Id);
        (await repository.FindTrackOfFileAsync(MediaSource.DefaultId, "Band/cover.jpg")).Should().BeNull();
        (await repository.FindTrackOfFileAsync(MediaSource.DefaultId, "Band/Other.flac")).Should().BeNull();
        (await repository.FindTrackOfFileAsync(Guid.NewGuid(), "Band/Song.flac")).Should().BeNull();
    }

    private async Task<Guid> AddUserAsync()
    {
        string name = "Importer " + Guid.NewGuid().ToString("N")[..8];
        User user = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Initials = "I",
            Color = "#123456",
            Role = UserRole.User,
            IsBuiltIn = false,
            CanImportFiles = true,
            CreatedAt = _time,
        };
        await using WaveMpDbContext dbContext = CreateDbContext();
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user.Id;
    }

    private static ImportItem Item(string fileName, ImportStatus status, DateTimeOffset time, Guid? userId = null)
    {
        return new ImportItem
        {
            Id = Guid.CreateVersion7(time),
            Origin = ImportOrigin.Upload,
            UserId = userId,
            FileName = fileName,
            Kind = MediaFileKind.Audio,
            Size = 1000,
            Status = status,
            CreatedAt = time,
            UpdatedAt = time,
        };
    }
}
