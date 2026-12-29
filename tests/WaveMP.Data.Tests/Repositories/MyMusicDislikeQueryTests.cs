using AwesomeAssertions;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// A song with a thumbs down of the user never belongs to the "my music" of the user, whichever way it would belong to
/// it: no list, count, album or artist page or random selection of the "my music" contains it.
/// </summary>
[TestFixture]
[Category("Integration")]
public class MyMusicDislikeQueryTests : LibraryDatabaseTests
{
    /// <summary>
    /// The ways a song belongs to the "my music".
    /// </summary>
    public enum Way
    {
        Rated,
        FavoriteSong,
        FavoriteAlbum,
        FavoriteArtist,
        OwnPlaylist,
    }

    protected override string DatabaseName => "wavemp_tests_data_my_music_dislikes";

    [TestCase(Way.Rated)]
    [TestCase(Way.FavoriteSong)]
    [TestCase(Way.FavoriteAlbum)]
    [TestCase(Way.FavoriteArtist)]
    [TestCase(Way.OwnPlaylist)]
    public async Task MyMusic_SongWithThumbsDown_IsLeftOutOfEveryList(Way way)
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await SeedAsync(library, way, dislike: true);

        IReadOnlyList<string> titles = await MyTrackTitlesAsync(user);
        Page<AlbumRow> albums = await ListAlbumsAsync(user);
        Page<ArtistRow> artists = await ListArtistsAsync(user);
        Page<GenreRow> genres = await new TrackRepository(CreateDbContext()).ListGenresAsync(
            new GenreListQuery(0, 100, GenreSortField.Name, SortDirection.Asc, UserId: user.Id, MyMusic: true));
        Page<YearRow> years = await new TrackRepository(CreateDbContext()).ListYearsAsync(
            new YearListQuery(0, 100, SortDirection.Desc, user.Id, MyMusic: true));
        Page<TrackRow> random = await new TrackRepository(CreateDbContext()).ListRandomAsync(
            new RandomTrackQuery(user.Id, 100, MyMusic: true));

        // Opening is rated and stays; Ballad (the only song of Second Album and of 2010) has the thumbs down. With
        // the favorite artist, Clip and Hit Two of Beta Singer stay.
        bool artist = way == Way.FavoriteArtist;
        titles.Should().Contain("Opening").And.NotContain("Ballad");
        titles.Should().HaveCount(artist ? 3 : 1);
        albums.Items.Select(album => album.Title).Should().Contain("First Album").And.NotContain("Second Album");
        artists.Items.SingleOrDefault(row => row.Id == library.Beta.Id)?.TrackCount.Should().Be(2);
        artists.Items.Any(row => row.Id == library.Beta.Id).Should().Be(artist);
        (genres.Items.SingleOrDefault(genre => genre.Name == "Pop")?.TrackCount ?? 0).Should().Be(artist ? 1 : 0);
        years.Items.Select(year => year.Year).Should().NotContain(2010);
        random.Items.Select(track => track.Title).Should().NotContain("Ballad").And.Contain("Opening");
        random.Total.Should().Be(artist ? 2 : 1);
    }

    [TestCase(Way.Rated)]
    [TestCase(Way.FavoriteSong)]
    [TestCase(Way.FavoriteAlbum)]
    [TestCase(Way.FavoriteArtist)]
    [TestCase(Way.OwnPlaylist)]
    public async Task MyMusic_SongWithoutThumbsDown_BelongsToIt(Way way)
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await SeedAsync(library, way, dislike: false);

        IReadOnlyList<string> titles = await MyTrackTitlesAsync(user);
        Page<AlbumRow> albums = await ListAlbumsAsync(user);

        titles.Should().Contain(["Opening", "Ballad"]);
        albums.Items.Select(album => album.Title).Should().Contain("Second Album");
    }

    [TestCase(Way.Rated)]
    [TestCase(Way.FavoriteSong)]
    [TestCase(Way.FavoriteAlbum)]
    [TestCase(Way.FavoriteArtist)]
    [TestCase(Way.OwnPlaylist)]
    public async Task AlbumAndArtistPages_MyMusicWithThumbsDown_LeaveTheSongOutOfListsAndCounts(Way way)
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await SeedAsync(library, way, dislike: true);
        TrackRepository tracks = new(CreateDbContext());

        AlbumRow album = (await new AlbumRepository(CreateDbContext())
            .FindAsync(library.SecondAlbum.Id, user.Id, myMusic: true))!;
        AlbumRow wholeAlbum = (await new AlbumRepository(CreateDbContext())
            .FindAsync(library.SecondAlbum.Id, user.Id, myMusic: false))!;
        Page<TrackRow> albumTracks = await tracks.ListAsync(new TrackListQuery(
            0,
            100,
            TrackSortField.Album,
            SortDirection.Asc,
            AlbumId: library.SecondAlbum.Id,
            UserId: user.Id,
            MyMusic: true));
        ArtistRow artist = (await new ArtistRepository(CreateDbContext())
            .FindAsync(library.Beta.Id, user.Id, myMusic: true))!;
        Page<AlbumRow> artistAlbums = await new AlbumRepository(CreateDbContext()).ListAsync(new AlbumListQuery(
            0,
            100,
            AlbumSortField.Year,
            SortDirection.Asc,
            ArtistId: library.Beta.Id,
            UserId: user.Id,
            MyMusic: true));

        album.Should().BeEquivalentTo(new { TrackCount = 0, DurationMilliseconds = 0.0, Genre = (string?)null });
        wholeAlbum.Should().BeEquivalentTo(new { TrackCount = 1, Genre = "Pop" });
        albumTracks.Items.Should().BeEmpty();
        // With the favorite artist, Clip (no album) and Hit Two (Hits Collection) of Beta Singer stay.
        bool favoriteArtist = way == Way.FavoriteArtist;
        artist.Should().BeEquivalentTo(
            new { TrackCount = favoriteArtist ? 2 : 0, AlbumCount = favoriteArtist ? 1 : 0 });
        string[] expectedAlbums = favoriteArtist ? ["Hits Collection"] : [];
        artistAlbums.Items.Select(row => row.Title).Should().Equal(expectedAlbums);
    }

    [Test]
    public async Task FavoriteAlbum_WithOneSongWithThumbsDown_CountsOnlyTheOtherSongs()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Favorite(user, library.FirstAlbum);
        seed.Dislike(user, library.Closing);
        await SaveAsync(seed);

        AlbumRow listed = (await ListAlbumsAsync(user)).Items.Single();
        AlbumRow page = (await new AlbumRepository(CreateDbContext())
            .FindAsync(library.FirstAlbum.Id, user.Id, myMusic: true))!;
        ArtistRow alpha = (await ListArtistsAsync(user)).Items.Single(row => row.Id == library.Alpha.Id);

        // Opening (3:00) and Duet (2:00) stay, Closing (4:00) has the thumbs down.
        foreach (AlbumRow album in new[] { listed, page })
        {
            album.Should().BeEquivalentTo(new
            {
                Title = "First Album",
                TrackCount = 2,
                DurationMilliseconds = TimeSpan.FromMinutes(5).TotalMilliseconds,
                IsFavorite = true,
            });
        }

        alpha.Should().BeEquivalentTo(new { TrackCount = 2, AlbumCount = 1 });
        (await MyTrackTitlesAsync(user)).Should().Equal("Opening", "Duet");
    }

    [Test]
    public async Task FavoriteAlbum_WithEverySongWithThumbsDown_LeavesTheMyMusic()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Favorite(user, library.SecondAlbum);
        seed.Dislike(user, library.Ballad);
        seed.Rating(user, library.Opening, 3);
        await SaveAsync(seed);

        Page<AlbumRow> albums = await ListAlbumsAsync(user);
        Page<ArtistRow> artists = await ListArtistsAsync(user);

        albums.Items.Select(album => album.Title).Should().Equal("First Album");
        artists.Items.Select(artist => artist.Name).Should().Equal("Alpha Band");
    }

    [Test]
    public async Task FavoriteAlbumArtist_WithThumbsDown_LeavesOutTheSongOfAnotherArtist()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Favorite(user, library.Alpha);
        seed.Dislike(user, library.Duet);
        await SaveAsync(seed);

        IReadOnlyList<string> titles = await MyTrackTitlesAsync(user);
        Page<ArtistRow> artists = await ListArtistsAsync(user);

        // Duet of Guest Star belongs to the "my music" only through Alpha Band, the album artist of First Album.
        titles.Should().Equal("Opening", "Closing", "Hit One");
        artists.Items.Select(artist => (artist.Name, artist.TrackCount, artist.AlbumCount))
            .Should().Equal(("Alpha Band", 3, 2));
    }

    [Test]
    public async Task MyMusic_ThumbsDownOfAnotherProfile_DoesNotChangeIt()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        User other = seed.User();
        seed.Rating(user, library.Ballad, 4);
        seed.Favorite(user, library.SecondAlbum);
        seed.Rating(other, library.Ballad, 2);
        seed.Dislike(other, library.Ballad);
        await SaveAsync(seed);

        IReadOnlyList<string> own = await MyTrackTitlesAsync(user);
        IReadOnlyList<string> foreign = await MyTrackTitlesAsync(other);
        AlbumRow album = (await new AlbumRepository(CreateDbContext())
            .FindAsync(library.SecondAlbum.Id, user.Id, myMusic: true))!;

        own.Should().Equal("Ballad");
        foreign.Should().BeEmpty();
        album.TrackCount.Should().Be(1);
    }

    [Test]
    public async Task MyMusicCounts_WithoutThumbsDown_CountOnlyTheSongsOfTheMyMusic()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Rating(user, library.Opening, 4);
        await SaveAsync(seed);

        AlbumRow album = (await ListAlbumsAsync(user)).Items.Single();
        ArtistRow artist = (await ListArtistsAsync(user)).Items.Single();
        ArtistRow wholeArtist = (await new ArtistRepository(CreateDbContext()).FindAsync(library.Alpha.Id, user.Id))!;

        album.Should().BeEquivalentTo(new { Title = "First Album", TrackCount = 1, Genre = "Rock" });
        artist.Should().BeEquivalentTo(new { Name = "Alpha Band", TrackCount = 1, AlbumCount = 1 });
        wholeArtist.Should().BeEquivalentTo(new { TrackCount = 4, AlbumCount = 2 });
    }

    /// <summary>
    /// The user rates Opening and brings Ballad into the "my music" the given way, optionally with a thumbs down for
    /// Ballad. Both rows are seeded directly, so also the favorite song and the thumbs down exist side by side, which
    /// the repositories never store.
    /// </summary>
    private async Task<User> SeedAsync(StandardLibrary library, Way way, bool dislike)
    {
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Rating(user, library.Opening, 3);
        switch (way)
        {
            case Way.Rated:
                seed.Rating(user, library.Ballad, 5);
                break;
            case Way.FavoriteSong:
                seed.Favorite(user, library.Ballad);
                break;
            case Way.FavoriteAlbum:
                seed.Favorite(user, library.SecondAlbum);
                break;
            case Way.FavoriteArtist:
                seed.Favorite(user, library.Beta);
                break;
            case Way.OwnPlaylist:
                seed.Playlist(user, "Mine", library.Ballad);
                break;
        }

        if (dislike)
        {
            seed.Dislike(user, library.Ballad);
        }

        await SaveAsync(seed);
        return user;
    }

    private async Task<IReadOnlyList<string>> MyTrackTitlesAsync(User user)
    {
        Page<TrackRow> page = await new TrackRepository(CreateDbContext()).ListAsync(new TrackListQuery(
            0,
            100,
            TrackSortField.Album,
            SortDirection.Asc,
            UserId: user.Id,
            MyMusic: true));
        return [.. page.Items.Select(track => track.Title)];
    }

    private Task<Page<AlbumRow>> ListAlbumsAsync(User user)
    {
        return new AlbumRepository(CreateDbContext()).ListAsync(
            new AlbumListQuery(0, 100, AlbumSortField.Title, SortDirection.Asc, UserId: user.Id, MyMusic: true));
    }

    private Task<Page<ArtistRow>> ListArtistsAsync(User user)
    {
        return new ArtistRepository(CreateDbContext()).ListAsync(
            new ArtistListQuery(0, 100, ArtistSortField.Name, SortDirection.Asc, UserId: user.Id, MyMusic: true));
    }
}
