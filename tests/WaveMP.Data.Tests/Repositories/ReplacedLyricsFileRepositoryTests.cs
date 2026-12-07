using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class ReplacedLyricsFileRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _time = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_replaced_lyrics_files";

    [SetUp]
    public async Task ClearReplacedLyricsFilesAsync()
    {
        await CreateDbContext().ReplacedLyricsFiles.ExecuteDeleteAsync();
    }

    [Test]
    public async Task AddAsync_Entry_SavesItWithoutTrackingIt()
    {
        ReplacedLyricsFile file = Entry("Band", "Song.lrc", _time);
        await using WaveMpDbContext dbContext = CreateDbContext();

        await new ReplacedLyricsFileRepository(dbContext).AddAsync(file);

        dbContext.ChangeTracker.Entries().Should().BeEmpty();
        (await CreateDbContext().ReplacedLyricsFiles.SingleAsync()).Should().BeEquivalentTo(file);
    }

    [Test]
    public async Task ListInFolderAsync_SeveralFolders_ReturnsTheFolderLatestFirst()
    {
        ReplacedLyricsFile older = Entry("Band", "Song.lrc", _time);
        ReplacedLyricsFile newer = Entry("Band", "Other.lrc", _time.AddMinutes(5));
        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            ReplacedLyricsFileRepository repository = new(dbContext);
            await repository.AddAsync(older);
            await repository.AddAsync(newer);
            await repository.AddAsync(Entry("Band/Live", "Song.lrc", _time));
            ReplacedLyricsFile otherSource = Entry("Band", "Song.lrc", _time);
            otherSource.SourceId = Guid.NewGuid();
            await repository.AddAsync(otherSource);
        }

        IReadOnlyList<ReplacedLyricsFile> listed = await new ReplacedLyricsFileRepository(CreateDbContext())
            .ListInFolderAsync(MediaSource.DefaultId, "Band");

        listed.Select(file => file.Id).Should().Equal(newer.Id, older.Id);
    }

    [Test]
    public async Task FindAsync_KnownAndUnknownId_ReturnsTheEntryOrNull()
    {
        ReplacedLyricsFile file = Entry(string.Empty, "Song.lrc", _time);
        await new ReplacedLyricsFileRepository(CreateDbContext()).AddAsync(file);

        ReplacedLyricsFileRepository repository = new(CreateDbContext());
        (await repository.FindAsync(file.Id)).Should().BeEquivalentTo(file);
        (await repository.FindAsync(Guid.NewGuid())).Should().BeNull();
    }

    private static ReplacedLyricsFile Entry(string folder, string name, DateTimeOffset replacedAt)
    {
        return new ReplacedLyricsFile
        {
            Id = Guid.CreateVersion7(replacedAt),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = folder,
            FileName = name,
            CopyPath = replacedAt.ToUnixTimeSeconds() + "-" + Guid.NewGuid().ToString("N") + "/" + name,
            Size = 10,
            Sha256 = new string('c', 64),
            ReplacedAt = replacedAt,
        };
    }
}
