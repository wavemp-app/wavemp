using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// The thumbs down of tracks and how it excludes the favorite (heart) of the same track.
/// </summary>
[TestFixture]
[Category("Integration")]
public class TrackDislikeRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _start = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_dislikes";

    [Test]
    public async Task AddAsync_NewTrack_AddsTheThumbsDown()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync();

        bool found = await CreateRepository().AddAsync(user.Id, library.Ballad.Id, _start);

        found.Should().BeTrue();
        (await DislikesOfAsync(user)).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { TrackId = library.Ballad.Id, CreatedAt = _start });
    }

    [Test]
    public async Task AddAsync_TrackDislikedBefore_KeepsTheFirstTime()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync();
        await CreateRepository().AddAsync(user.Id, library.Ballad.Id, _start);

        bool found = await CreateRepository().AddAsync(user.Id, library.Ballad.Id, _start.AddHours(1));

        found.Should().BeTrue();
        (await DislikesOfAsync(user)).Should().ContainSingle().Which.CreatedAt.Should().Be(_start);
    }

    [Test]
    public async Task AddAsync_FavoriteTrack_RemovesOnlyTheFavoriteOfThatTrackAndUser()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        User other = seed.User();
        seed.Favorite(user, library.Ballad);
        seed.Favorite(user, library.Opening);
        seed.Favorite(user, library.SecondAlbum);
        seed.Favorite(user, library.Beta);
        seed.Favorite(other, library.Ballad);
        seed.Rating(user, library.Ballad, 4);
        await SaveAsync(seed);

        await CreateRepository().AddAsync(user.Id, library.Ballad.Id, _start);

        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.Favorites.Where(favorite => favorite.UserId == user.Id)
                .Select(favorite => favorite.TrackId ?? favorite.AlbumId ?? favorite.ArtistId)
                .ToListAsync())
            .Should().BeEquivalentTo(new Guid?[] { library.Opening.Id, library.SecondAlbum.Id, library.Beta.Id });
        (await dbContext.Favorites.CountAsync(favorite => favorite.UserId == other.Id)).Should().Be(1);
        (await dbContext.TrackRatings.SingleAsync(rating => rating.UserId == user.Id)).Rating.Should().Be(4);
    }

    [Test]
    public async Task FavoriteAddAsync_DislikedTrack_RemovesTheThumbsDown()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        User other = seed.User();
        seed.Dislike(user, library.Ballad);
        seed.Dislike(user, library.Opening);
        seed.Dislike(other, library.Ballad);
        await SaveAsync(seed);

        FavoriteChangeStatus status = await new FavoriteRepository(CreateDbContext()).AddAsync(
            NewTrackFavorite(user, library.Ballad));

        status.Should().Be(FavoriteChangeStatus.Added);
        (await DislikesOfAsync(user)).Select(dislike => dislike.TrackId).Should().Equal(library.Opening.Id);
        (await DislikesOfAsync(other)).Should().ContainSingle();
    }

    [Test]
    public async Task FavoriteAddAsync_AlbumOfADislikedTrack_KeepsTheThumbsDown()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Dislike(user, library.Ballad);
        await SaveAsync(seed);

        await new FavoriteRepository(CreateDbContext()).AddAsync(new Favorite
        {
            Id = Guid.CreateVersion7(_start),
            UserId = user.Id,
            Type = FavoriteType.Album,
            AlbumId = library.SecondAlbum.Id,
            CreatedAt = _start,
        });

        (await DislikesOfAsync(user)).Should().ContainSingle();
    }

    [Test]
    public async Task AddAsync_UnknownTrack_ReturnsFalseAndAddsNothing()
    {
        await SeedStandardLibraryAsync();
        User user = await AddUserAsync();

        bool found = await CreateRepository().AddAsync(user.Id, Guid.NewGuid(), _start);

        found.Should().BeFalse();
        (await DislikesOfAsync(user)).Should().BeEmpty();
    }

    [Test]
    public async Task AddAsync_DeletedUser_ThrowsUserNotFound()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync();
        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.Users.Where(candidate => candidate.Id == user.Id).ExecuteDeleteAsync();
        }

        Func<Task> add = () => CreateRepository().AddAsync(user.Id, library.Ballad.Id, _start);

        (await add.Should().ThrowAsync<UserNotFoundException>()).Which.UserId.Should().Be(user.Id);
    }

    [Test]
    public async Task RemoveAsync_DislikedTrack_RemovesOnlyItsThumbsDown()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        User other = seed.User();
        seed.Dislike(user, library.Ballad);
        seed.Dislike(user, library.Opening);
        seed.Dislike(other, library.Ballad);
        await SaveAsync(seed);

        bool found = await CreateRepository().RemoveAsync(user.Id, library.Ballad.Id);
        bool again = await CreateRepository().RemoveAsync(user.Id, library.Ballad.Id);

        found.Should().BeTrue();
        again.Should().BeTrue();
        (await DislikesOfAsync(user)).Select(dislike => dislike.TrackId).Should().Equal(library.Opening.Id);
        (await DislikesOfAsync(other)).Should().ContainSingle();
    }

    [Test]
    public async Task RemoveAsync_UnknownTrack_ReturnsFalse()
    {
        await SeedStandardLibraryAsync();
        User user = await AddUserAsync();

        (await CreateRepository().RemoveAsync(user.Id, Guid.NewGuid())).Should().BeFalse();
    }

    [Test]
    public async Task ParallelFavoriteAndThumbsDown_ManyRounds_NeverLeaveBoth()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync();
        Track[] tracks = [library.Opening, library.Closing, library.Duet, library.Ballad, library.HitOne];

        for (int round = 0; round < 10; round++)
        {
            // One context per change, created before they run at the same time.
            List<Func<Task>> changes = [];
            foreach (Track track in tracks)
            {
                FavoriteRepository favoriteRepository = new(CreateDbContext());
                ITrackDislikeRepository dislikeRepository = CreateRepository();
                changes.Add(() => favoriteRepository.AddAsync(NewTrackFavorite(user, track)));
                changes.Add(() => dislikeRepository.AddAsync(user.Id, track.Id, _start));
            }

            await Task.WhenAll(changes.Select(Task.Run));

            await using WaveMpDbContext dbContext = CreateDbContext();
            List<Guid?> favorites = await dbContext.Favorites
                .Where(favorite => favorite.UserId == user.Id)
                .Select(favorite => favorite.TrackId)
                .ToListAsync();
            List<Guid> dislikes = await dbContext.TrackDislikes
                .Where(dislike => dislike.UserId == user.Id)
                .Select(dislike => dislike.TrackId)
                .ToListAsync();
            foreach (Track track in tracks)
            {
                (favorites.Contains(track.Id) ^ dislikes.Contains(track.Id)).Should().BeTrue(
                    $"in round {round} {track.Title} is either a favorite or disliked, never both or none");
            }
        }
    }

    [Test]
    public async Task DeleteTrackOrUser_WithExecuteDelete_RemovesTheirThumbsDown()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        User other = seed.User();
        seed.Dislike(user, library.Ballad);
        seed.Dislike(user, library.Opening);
        seed.Dislike(other, library.Opening);
        await SaveAsync(seed);

        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.Tracks.Where(track => track.Id == library.Ballad.Id).ExecuteDeleteAsync();
            await dbContext.Users.Where(candidate => candidate.Id == other.Id).ExecuteDeleteAsync();
        }

        await using WaveMpDbContext check = CreateDbContext();
        (await check.TrackDislikes.Select(dislike => dislike.TrackId).ToListAsync())
            .Should().Equal(library.Opening.Id);
    }

    private ITrackDislikeRepository CreateRepository()
    {
        return new TrackDislikeRepository(CreateDbContext());
    }

    private async Task<User> AddUserAsync()
    {
        LibrarySeed seed = new();
        User user = seed.User();
        await SaveAsync(seed);
        return user;
    }

    private async Task<List<TrackDislike>> DislikesOfAsync(User user)
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        return await dbContext.TrackDislikes.AsNoTracking()
            .Where(dislike => dislike.UserId == user.Id)
            .ToListAsync();
    }

    private static Favorite NewTrackFavorite(User user, Track track)
    {
        return new Favorite
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            Type = FavoriteType.Track,
            TrackId = track.Id,
            CreatedAt = _start,
        };
    }
}
