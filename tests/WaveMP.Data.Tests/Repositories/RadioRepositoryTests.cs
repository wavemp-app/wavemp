using AwesomeAssertions;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class RadioRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_radio";

    [Test]
    public async Task ExistsAsync_EverySeedType_FindsOnlyExistingRows()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        IRadioRepository repository = CreateRepository();

        (await repository.ExistsAsync(RadioSeedType.Artist, library.Alpha.Id)).Should().BeTrue();
        (await repository.ExistsAsync(RadioSeedType.Album, library.FirstAlbum.Id)).Should().BeTrue();
        (await repository.ExistsAsync(RadioSeedType.Track, library.Ballad.Id)).Should().BeTrue();
        (await repository.ExistsAsync(RadioSeedType.Genre, library.Opening.GenreId!.Value)).Should().BeTrue();
        (await repository.ExistsAsync(RadioSeedType.Artist, library.Ballad.Id)).Should().BeFalse();
        (await repository.ExistsAsync(RadioSeedType.Mood, Guid.NewGuid())).Should().BeFalse();
    }

    [Test]
    public async Task FindNameAsync_EverySeedType_ReturnsTheNameOfExistingRows()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        IRadioRepository repository = CreateRepository();

        (await repository.FindNameAsync(RadioSeedType.Artist, library.Alpha.Id)).Should().Be(library.Alpha.Name);
        (await repository.FindNameAsync(RadioSeedType.Album, library.FirstAlbum.Id))
            .Should().Be(library.FirstAlbum.Title);
        (await repository.FindNameAsync(RadioSeedType.Track, library.Ballad.Id)).Should().Be(library.Ballad.Title);
        (await repository.FindNameAsync(RadioSeedType.Genre, library.Opening.GenreId!.Value))
            .Should().NotBeNullOrEmpty();
        (await repository.FindNameAsync(RadioSeedType.Artist, library.Ballad.Id)).Should().BeNull();
        (await repository.FindNameAsync(RadioSeedType.Mood, Guid.NewGuid())).Should().BeNull();
    }

    [Test]
    public async Task ListGenreKeysAsync_Genres_ReturnsTheNormalizedNameOfEachGenre()
    {
        LibrarySeed seed = new();
        Genre hipHop = seed.GenreOf("Hip-Hop")!;
        Genre metal = seed.GenreOf("Industrial Metal")!;
        await SaveAsync(seed);

        IReadOnlyDictionary<Guid, string> keys = await CreateRepository().ListGenreKeysAsync();

        keys.Should().Contain(hipHop.Id, "hiphop").And.Contain(metal.Id, "industrialmetal");
    }

    [Test]
    public async Task ListPlaysAsync_PlaysOfSeveralUsers_ReturnsTheNewestOfTheUser()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        User other = seed.User();
        seed.Play(user, library.Opening, _now.AddHours(-3));
        seed.Play(user, library.Ballad, _now.AddHours(-1));
        seed.Play(user, library.Closing, _now.AddHours(-2));
        seed.Play(other, library.HitOne, _now);
        await SaveAsync(seed);

        IReadOnlyList<RadioPlayRow> plays = await CreateRepository().ListPlaysAsync(user.Id, 2);

        plays.Select(play => play.TrackId).Should().Equal(library.Ballad.Id, library.Closing.Id);
    }

    [Test]
    public async Task ListTracksAsync_Tracks_ReturnsWhatTheRadioWeighsForTheUser()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Favorite(user, library.Opening);
        seed.Rating(user, library.Opening, 4);
        seed.Dislike(user, library.Ballad);
        await SaveAsync(seed);

        IReadOnlyList<RadioTrackRow> rows = await CreateRepository().ListTracksAsync(
            user.Id,
            [library.Opening.Id, library.Ballad.Id, Guid.NewGuid()]);

        rows.Should().BeEquivalentTo(
        [
            new RadioTrackRow(
                library.Opening.Id,
                [library.Alpha.Id],
                library.FirstAlbum.Id,
                library.Opening.GenreId,
                null,
                2001,
                true,
                true,
                4,
                false),
            new RadioTrackRow(
                library.Ballad.Id,
                [library.Beta.Id],
                library.SecondAlbum.Id,
                library.Ballad.GenreId,
                null,
                2010,
                true,
                false,
                0,
                true),
        ]);
    }

    [Test]
    public async Task ListSeedTracksAsync_AlbumArtistAndTrack_ReturnTheirTracks()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        IRadioRepository repository = CreateRepository();
        Guid userId = await AddUserAsync();

        IReadOnlyList<RadioTrackRow> album = await repository.ListSeedTracksAsync(
            userId,
            RadioSeedType.Album,
            library.FirstAlbum.Id,
            100);
        IReadOnlyList<RadioTrackRow> artist = await repository.ListSeedTracksAsync(
            userId,
            RadioSeedType.Artist,
            library.Beta.Id,
            100);
        IReadOnlyList<RadioTrackRow> track = await repository.ListSeedTracksAsync(
            userId,
            RadioSeedType.Track,
            library.Duet.Id,
            100);

        album.Select(row => row.TrackId).Should()
            .BeEquivalentTo([library.Opening.Id, library.Closing.Id, library.Duet.Id]);
        artist.Select(row => row.TrackId).Should()
            .BeEquivalentTo([library.Ballad.Id, library.HitTwo.Id, library.Clip.Id]);
        track.Select(row => row.TrackId).Should().Equal(library.Duet.Id);
    }

    [Test]
    public async Task ListCandidatesAsync_GenreAndExclusions_LeavesOutThumbsDownExcludedAndVideoOnly()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Dislike(user, library.HitOne);
        await SaveAsync(seed);
        IRadioRepository repository = CreateRepository();

        IReadOnlyList<RadioTrackRow> pop = await repository.ListCandidatesAsync(
            new RadioCandidateQuery(user.Id, 100, false, [library.HitTwo.Id], GenreId: library.Ballad.GenreId));
        IReadOnlyList<RadioTrackRow> beta = await repository.ListCandidatesAsync(
            new RadioCandidateQuery(user.Id, 100, false, [], ArtistIds: [library.Beta.Id]));
        IReadOnlyList<RadioTrackRow> betaWithVideos = await repository.ListCandidatesAsync(
            new RadioCandidateQuery(user.Id, 100, true, [], ArtistIds: [library.Beta.Id]));

        pop.Select(row => row.TrackId).Should().Equal(library.Ballad.Id);
        beta.Select(row => row.TrackId).Should().BeEquivalentTo([library.Ballad.Id, library.HitTwo.Id]);
        betaWithVideos.Select(row => row.TrackId).Should()
            .BeEquivalentTo([library.Ballad.Id, library.HitTwo.Id, library.Clip.Id]);
    }

    [Test]
    public async Task ListCandidatesAsync_PlayedOnly_ReturnsTheMostPlayedTracksOfTheUser()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        User other = seed.User();
        for (int play = 0; play < 3; play++)
        {
            seed.Play(user, library.Ballad, _now.AddMinutes(-play));
            seed.Play(other, library.Duet, _now.AddMinutes(-play));
        }

        seed.Play(user, library.Opening, _now.AddHours(-1));
        seed.Play(user, library.Opening, _now.AddHours(-2));
        seed.Play(user, library.Closing, _now.AddHours(-3));
        await SaveAsync(seed);

        IReadOnlyList<RadioTrackRow> rows = await CreateRepository().ListCandidatesAsync(
            new RadioCandidateQuery(user.Id, 2, false, [], PlayedOnly: true));

        rows.Select(row => row.TrackId).Should().BeEquivalentTo([library.Ballad.Id, library.Opening.Id]);
    }

    [Test]
    public async Task ListStatsAsync_PlaysAndSkips_CountsThemPerTrackOfTheUser()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        User other = seed.User();
        seed.Play(user, library.Ballad, _now.AddDays(-2));
        seed.Play(user, library.Ballad, _now.AddDays(-1));
        seed.Skip(user, library.Ballad, _now);
        seed.Skip(user, library.Opening, _now);
        seed.Skip(user, library.Opening, _now.AddMinutes(1));
        seed.Skip(other, library.Opening, _now);
        seed.Play(other, library.Duet, _now);
        await SaveAsync(seed);

        IReadOnlyDictionary<Guid, RadioTrackStats> stats = await CreateRepository().ListStatsAsync(
            user.Id,
            [library.Ballad.Id, library.Opening.Id, library.Duet.Id]);

        stats.Should().BeEquivalentTo(new Dictionary<Guid, RadioTrackStats>
        {
            [library.Ballad.Id] = new(2, _now.AddDays(-1), 1),
            [library.Opening.Id] = new(0, null, 2),
        });
    }

    [Test]
    public async Task ListPlaylistNeighborsAsync_PlaylistsOfTheUser_CountsTheSharedPlaylists()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        User other = seed.User();
        seed.Playlist(user, "Drive", library.Opening, library.Ballad, library.HitTwo);
        seed.Playlist(user, "Calm", library.Ballad, library.Opening);
        seed.Playlist(user, "Other", library.Duet);
        seed.Playlist(other, "Foreign", library.Opening, library.LooseSong);
        await SaveAsync(seed);

        IReadOnlyDictionary<Guid, int> neighbors = await CreateRepository().ListPlaylistNeighborsAsync(
            user.Id,
            [library.Opening.Id],
            10);

        neighbors.Should().BeEquivalentTo(new Dictionary<Guid, int>
        {
            [library.Ballad.Id] = 2,
            [library.HitTwo.Id] = 1,
        });
    }

    [Test]
    public async Task ListFavoriteArtistIdsAsync_FavoriteArtistsAndAlbums_ReturnsTheirArtists()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Favorite(user, library.Guest);
        seed.Favorite(user, library.SecondAlbum);
        seed.Favorite(user, library.Opening);
        await SaveAsync(seed);

        IReadOnlyList<Guid> artists = await CreateRepository().ListFavoriteArtistIdsAsync(user.Id);

        artists.Should().BeEquivalentTo([library.Guest.Id, library.Beta.Id]);
    }

    [Test]
    public async Task ListStationsAsync_PlaysOfTheUser_ComeFirstAndTheLargestFollow()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Play(user, library.Ballad, _now);
        seed.Play(user, library.HitTwo, _now.AddMinutes(-5));
        await SaveAsync(seed);

        RadioStationsRow stations = await CreateRepository().ListStationsAsync(user.Id, 100, 2);

        // Beta Singer is heard most; Alpha Band has the most songs of the library.
        stations.Artists.Select(artist => artist.Name).Should().Equal("Beta Singer", "Alpha Band");
        stations.Artists[0].TrackCount.Should().Be(3);
        stations.Genres.Select(genre => genre.Name).Should().Equal("Pop", "Rock");
        stations.Genres.Select(genre => genre.TrackCount).Should().Equal(3, 3);
        stations.Moods.Should().BeEmpty();
    }

    private IRadioRepository CreateRepository()
    {
        return new RadioRepository(CreateDbContext());
    }

    private async Task<Guid> AddUserAsync()
    {
        LibrarySeed seed = new();
        User user = seed.User();
        await SaveAsync(seed);
        return user.Id;
    }
}
