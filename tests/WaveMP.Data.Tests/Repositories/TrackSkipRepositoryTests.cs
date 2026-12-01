using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class TrackSkipRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _time = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_track_skips";

    [Test]
    public async Task AddAsync_ExistingTrack_SavesTheSkip()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync();

        bool added = await CreateRepository().AddAsync(Skip(user.Id, library.Opening.Id));

        added.Should().BeTrue();
        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.TrackSkips.SingleAsync()).Should().BeEquivalentTo(
            new { UserId = user.Id, TrackId = library.Opening.Id, SkippedAt = _time });
    }

    [Test]
    public async Task AddAsync_MissingTrack_ReturnsFalseAndSavesNothing()
    {
        await SeedStandardLibraryAsync();
        User user = await AddUserAsync();

        bool added = await CreateRepository().AddAsync(Skip(user.Id, Guid.NewGuid()));

        added.Should().BeFalse();
        (await CreateDbContext().TrackSkips.AnyAsync()).Should().BeFalse();
    }

    [Test]
    public async Task AddAsync_MissingUser_Throws()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        var userId = Guid.NewGuid();

        Func<Task> add = () => CreateRepository().AddAsync(Skip(userId, library.Opening.Id));

        (await add.Should().ThrowAsync<UserNotFoundException>()).Which.UserId.Should().Be(userId);
    }

    [Test]
    public async Task DeleteTrack_WithSkips_RemovesItsSkips()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync();
        await CreateRepository().AddAsync(Skip(user.Id, library.Opening.Id));
        await CreateRepository().AddAsync(Skip(user.Id, library.Ballad.Id));

        await using WaveMpDbContext dbContext = CreateDbContext();
        await dbContext.Tracks.Where(track => track.Id == library.Opening.Id).ExecuteDeleteAsync();

        (await dbContext.TrackSkips.Select(skip => skip.TrackId).ToListAsync()).Should().Equal(library.Ballad.Id);
    }

    private static TrackSkip Skip(Guid userId, Guid trackId)
    {
        return new TrackSkip
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TrackId = trackId,
            SkippedAt = _time,
        };
    }

    private ITrackSkipRepository CreateRepository()
    {
        return new TrackSkipRepository(CreateDbContext());
    }

    private async Task<User> AddUserAsync()
    {
        LibrarySeed seed = new();
        User user = seed.User();
        await SaveAsync(seed);
        return user;
    }
}
