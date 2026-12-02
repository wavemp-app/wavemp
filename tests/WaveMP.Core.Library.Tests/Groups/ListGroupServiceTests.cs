using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Library.Albums;
using WaveMP.Core.Library.Artists;
using WaveMP.Core.Library.Groups;
using WaveMP.Core.Library.Tracks;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Library.Tests.Groups;

[TestFixture]
public class ListGroupServiceTests
{
    private static readonly Guid _firstAlbum = Guid.NewGuid();
    private static readonly Guid _secondAlbum = Guid.NewGuid();
    private static readonly Guid _alpha = Guid.NewGuid();
    private static readonly Guid _beta = Guid.NewGuid();
    private static readonly Guid _rock = Guid.NewGuid();

    private ITrackRepository _tracks = null!;
    private IAlbumRepository _albums = null!;
    private IArtistRepository _artists = null!;
    private ListGroupService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _tracks = Substitute.For<ITrackRepository>();
        _albums = Substitute.For<IAlbumRepository>();
        _artists = Substitute.For<IArtistRepository>();
        _albums.ListGroupAlbumsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => (IReadOnlyList<GroupAlbumRow>)[.. call.Arg<IReadOnlyCollection<Guid>>().Select(Album)]);
        _artists.ListGroupArtistsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => (IReadOnlyList<GroupArtistRow>)[.. call.Arg<IReadOnlyCollection<Guid>>().Select(Artist)]);
        _tracks.ListGroupGenresAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => (IReadOnlyList<GroupGenreRow>)[.. call.Arg<IReadOnlyCollection<Guid>>()
                .Select(id => new GroupGenreRow(id, "Rock"))]);
        _service = new ListGroupService(_tracks, _albums, _artists);
    }

    [Test]
    public async Task ListTrackGroupsAsync_WithoutSort_ReadsTheKeysWithTheDefaultsOfTheList()
    {
        var userId = Guid.NewGuid();
        GivenTrackKeys();

        await _service.ListTrackGroupsAsync(
            new TrackListRequest(5, 10, Genre: "  Rock ", UserId: userId, MyMusic: true));

        await _tracks.Received(1).ListGroupKeysAsync(
            new TrackListQuery(
                5,
                10,
                TrackSortField.AlbumArtist,
                SortDirection.Asc,
                Genre: "Rock",
                UserId: userId,
                MyMusic: true),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ListTrackGroupsAsync_RelevanceWithoutSearch_FallsBackLikeTheList()
    {
        GivenTrackKeys();

        await _service.ListTrackGroupsAsync(new TrackListRequest(0, 10, TrackSortField.Relevance, MyMusic: true));

        await _tracks.Received(1).ListGroupKeysAsync(
            new TrackListQuery(0, 10, TrackSortField.AlbumArtist, SortDirection.Asc),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ListTrackGroupsAsync_ByAlbumArtist_GroupsByAlbumThenByTheArtistOfTracksWithoutAlbum()
    {
        GivenTrackKeys(
            Track(_firstAlbum, _alpha, letter: "A"),
            Track(_firstAlbum, _beta, letter: "A"),
            Track(_secondAlbum, _beta, letter: "B"),
            Track(null, _beta, letter: "B"),
            Track(null, _beta, letter: "B"),
            Track(null, null, letter: "#"));

        Page<ListGroup> page = await _service.ListTrackGroupsAsync(new TrackListRequest(0, 100));

        page.Total.Should().Be(4);
        page.Items.Should().Equal(
            new ListGroup(AlbumGroup(_firstAlbum, "A"), 0, 2),
            new ListGroup(AlbumGroup(_secondAlbum, "B"), 2, 1),
            new ListGroup(ArtistGroup(_beta, "B"), 3, 2),
            new ListGroup(new ListItemGroup("unknown", ListGroupKind.Unknown, "#"), 5, 1));
    }

    [Test]
    public async Task ListTrackGroupsAsync_ByTitle_GroupsByTheLetterOfTheTitle()
    {
        GivenTrackKeys(
            Track(_firstAlbum, _alpha, letter: "C"),
            Track(_secondAlbum, _beta, letter: "C"),
            Track(_firstAlbum, _alpha, letter: "D"),
            Track(null, _alpha, letter: "#"));

        Page<ListGroup> page = await _service.ListTrackGroupsAsync(
            new TrackListRequest(0, 100, TrackSortField.Title));

        page.Items.Should().Equal(
            new ListGroup(new ListItemGroup("C", ListGroupKind.Letter, "C"), 0, 2),
            new ListGroup(new ListItemGroup("D", ListGroupKind.Letter, "D"), 2, 1),
            new ListGroup(new ListItemGroup("#", ListGroupKind.Letter, "#"), 3, 1));
        await _albums.DidNotReceiveWithAnyArgs().ListGroupAlbumsAsync(default!, default);
    }

    [Test]
    public async Task ListTrackGroupsAsync_ByArtistGenreAndYear_GroupsByThem()
    {
        GivenTrackKeys(
            Track(_firstAlbum, _alpha, _rock, 2001, "A"),
            Track(_secondAlbum, _alpha, _rock, 2001, "A"),
            Track(_secondAlbum, null, null, null, "#"));

        Page<ListGroup> byArtist = await _service.ListTrackGroupsAsync(
            new TrackListRequest(0, 100, TrackSortField.Artist));
        Page<ListGroup> byGenre = await _service.ListTrackGroupsAsync(
            new TrackListRequest(0, 100, TrackSortField.Genre));
        Page<ListGroup> byYear = await _service.ListTrackGroupsAsync(
            new TrackListRequest(0, 100, TrackSortField.Year));

        byArtist.Items.Should().Equal(
            new ListGroup(ArtistGroup(_alpha, "A"), 0, 2),
            new ListGroup(new ListItemGroup("unknown", ListGroupKind.Unknown, "#"), 2, 1));
        byGenre.Items.Should().Equal(
            new ListGroup(
                new ListItemGroup($"genre:{_rock}", ListGroupKind.Genre, "A", Genre: new GroupGenreRow(_rock, "Rock")),
                0,
                2),
            new ListGroup(new ListItemGroup("unknown", ListGroupKind.Unknown, "#"), 2, 1));
        byYear.Items.Should().Equal(
            new ListGroup(new ListItemGroup("year:2001", ListGroupKind.Year, Year: 2001), 0, 2),
            new ListGroup(new ListItemGroup("unknown", ListGroupKind.Unknown), 2, 1));
    }

    [TestCase(TrackSortField.Duration)]
    [TestCase(TrackSortField.FirstSeenAt)]
    [TestCase(TrackSortField.Rating)]
    public async Task ListTrackGroupsAsync_SortWithoutGroups_ReturnsAnEmptyPageWithoutReading(TrackSortField sort)
    {
        Page<ListGroup> page = await _service.ListTrackGroupsAsync(
            new TrackListRequest(0, 20, sort, UserId: Guid.NewGuid()));

        page.Total.Should().Be(0);
        await _tracks.DidNotReceiveWithAnyArgs().ListGroupKeysAsync(default(TrackListQuery)!, default);
    }

    [Test]
    public async Task ListTrackGroupsAsync_WithPage_ResolvesOnlyTheAlbumsAndArtistsOfThePage()
    {
        GivenTrackKeys(
            Track(_firstAlbum, _alpha),
            Track(_secondAlbum, _alpha),
            Track(_secondAlbum, _beta),
            Track(null, _alpha),
            Track(null, _beta));

        Page<ListGroup> page = await _service.ListTrackGroupsAsync(new TrackListRequest(1, 2));

        page.Should().BeEquivalentTo(new { Offset = 1, Limit = 2, Total = 4 });
        page.Items.Select(group => (group.Position, group.Count)).Should().Equal((1, 2), (3, 1));
        await _albums.Received(1).ListGroupAlbumsAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { _secondAlbum })),
            Arg.Any<CancellationToken>());
        await _artists.Received(1).ListGroupArtistsAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { _alpha })),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ListTrackGroupsAsync_AlbumDeletedMeanwhile_IsUnknownWithItsKey()
    {
        GivenTrackKeys(Track(_firstAlbum, _alpha, letter: "A"));
        _albums.ListGroupAlbumsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([]);

        Page<ListGroup> page = await _service.ListTrackGroupsAsync(new TrackListRequest(0, 10));

        page.Items.Should().Equal(
            new ListGroup(new ListItemGroup($"album:{_firstAlbum}", ListGroupKind.Unknown, "A"), 0, 1));
    }

    [Test]
    public async Task ListTrackGroupsAsync_OffsetBehindTheGroups_ReturnsAnEmptyPageWithTheTotal()
    {
        GivenTrackKeys(Track(_firstAlbum, _alpha));

        Page<ListGroup> page = await _service.ListTrackGroupsAsync(new TrackListRequest(5, 10));

        page.Should().BeEquivalentTo(new { Items = Array.Empty<ListGroup>(), Offset = 5, Limit = 10, Total = 1 });
    }

    [Test]
    public async Task GroupTracksAsync_PageOfTheList_GivesEveryTrackTheGroupOfTheGroupEndpoint()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        GroupKeyRow[] rows =
        [
            Track(_firstAlbum, _alpha, letter: "A", id: first),
            Track(_firstAlbum, _alpha, letter: "A", id: second),
            Track(null, _beta, letter: "B", id: third),
        ];
        GivenTrackKeys(rows);
        _tracks.ListGroupKeysAsync(
                TrackSortField.AlbumArtist,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(rows);

        IReadOnlyDictionary<Guid, ListItemGroup> items = await _service.GroupTracksAsync(
            new TrackListRequest(0, 100),
            [first, second, third]);
        Page<ListGroup> groups = await _service.ListTrackGroupsAsync(new TrackListRequest(0, 100));

        items[first].Should().Be(AlbumGroup(_firstAlbum, "A"));
        items[second].Should().Be(items[first]);
        items[third].Should().Be(ArtistGroup(_beta, "B"));
        groups.Items.Select(group => group.Group).Should().Equal(items[first], items[third]);
    }

    [Test]
    public async Task GroupTracksAsync_SortWithoutGroups_GivesNoGroupsWithoutReading()
    {
        IReadOnlyDictionary<Guid, ListItemGroup> items = await _service.GroupTracksAsync(
            new TrackListRequest(0, 100, TrackSortField.Duration),
            [Guid.NewGuid()]);

        items.Should().BeEmpty();
        await _tracks.DidNotReceiveWithAnyArgs().ListGroupKeysAsync(default, default(IReadOnlyCollection<Guid>)!);
    }

    [Test]
    public async Task ListAlbumGroupsAsync_ByArtist_GroupsByAlbumArtistWithTheLetterOfItsName()
    {
        GivenAlbumKeys(
            AlbumKey(_firstAlbum, _alpha, 2001, "A"),
            AlbumKey(_secondAlbum, _alpha, 2010, "A"),
            AlbumKey(Guid.NewGuid(), _beta, null, "B"),
            AlbumKey(Guid.NewGuid(), null, null, "#"));

        Page<ListGroup> page = await _service.ListAlbumGroupsAsync(new AlbumListRequest(0, 100, Genre: " Pop "));

        page.Total.Should().Be(3);
        page.Items.Should().Equal(
            new ListGroup(ArtistGroup(_alpha, "A"), 0, 2),
            new ListGroup(ArtistGroup(_beta, "B"), 2, 1),
            new ListGroup(new ListItemGroup("unknown", ListGroupKind.Unknown, "#"), 3, 1));
        await _albums.Received(1).ListGroupKeysAsync(
            new AlbumListQuery(0, 100, AlbumSortField.Artist, SortDirection.Asc, Genre: "Pop"),
            Arg.Any<CancellationToken>());
        await _albums.DidNotReceiveWithAnyArgs().ListGroupAlbumsAsync(default!, default);
    }

    [Test]
    public async Task ListAlbumGroupsAsync_ByTitle_GroupsByTheLetterFromTheDatabase()
    {
        GivenAlbumKeys(
            AlbumKey(Guid.NewGuid(), null, null, "1"),
            AlbumKey(Guid.NewGuid(), null, null, "A"),
            AlbumKey(Guid.NewGuid(), null, null, "A"),
            AlbumKey(Guid.NewGuid(), null, null, "B"),
            AlbumKey(Guid.NewGuid(), null, null, "#"));

        Page<ListGroup> page = await _service.ListAlbumGroupsAsync(
            new AlbumListRequest(0, 100, AlbumSortField.Title));

        page.Items.Should().Equal(
            new ListGroup(new ListItemGroup("1", ListGroupKind.Letter, "1"), 0, 1),
            new ListGroup(new ListItemGroup("A", ListGroupKind.Letter, "A"), 1, 2),
            new ListGroup(new ListItemGroup("B", ListGroupKind.Letter, "B"), 3, 1),
            new ListGroup(new ListItemGroup("#", ListGroupKind.Letter, "#"), 4, 1));
        await _albums.DidNotReceiveWithAnyArgs().ListGroupAlbumsAsync(default!, default);
        await _artists.DidNotReceiveWithAnyArgs().ListGroupArtistsAsync(default!, default);
    }

    [Test]
    public async Task ListAlbumGroupsAsync_ByYear_GroupsByYearAndAlbumsWithoutYearAsUnknown()
    {
        GivenAlbumKeys(
            AlbumKey(Guid.NewGuid(), _alpha, 2010, null),
            AlbumKey(Guid.NewGuid(), _beta, 2010, null),
            AlbumKey(Guid.NewGuid(), _beta, 2001, null),
            AlbumKey(Guid.NewGuid(), _beta, null, null));

        Page<ListGroup> page = await _service.ListAlbumGroupsAsync(
            new AlbumListRequest(0, 100, AlbumSortField.Year, SortDirection.Desc));

        page.Items.Should().Equal(
            new ListGroup(new ListItemGroup("year:2010", ListGroupKind.Year, Year: 2010), 0, 2),
            new ListGroup(new ListItemGroup("year:2001", ListGroupKind.Year, Year: 2001), 2, 1),
            new ListGroup(new ListItemGroup("unknown", ListGroupKind.Unknown), 3, 1));
    }

    [TestCase(AlbumSortField.FirstSeenAt, null)]
    [TestCase(AlbumSortField.Relevance, "alpha")]
    [TestCase(null, "alpha")]
    public async Task ListAlbumGroupsAsync_SortWithoutGroups_ReturnsAnEmptyPageWithoutReading(
        AlbumSortField? sort,
        string? search)
    {
        Page<ListGroup> page = await _service.ListAlbumGroupsAsync(new AlbumListRequest(10, 20, sort, Search: search));

        page.Should().BeEquivalentTo(new { Items = Array.Empty<ListGroup>(), Offset = 10, Limit = 20, Total = 0 });
        await _albums.DidNotReceiveWithAnyArgs().ListGroupKeysAsync(default(AlbumListQuery)!, default);
    }

    [Test]
    public async Task GroupAlbumsAsync_ByArtist_GivesEveryAlbumItsAlbumArtist()
    {
        var album = Guid.NewGuid();
        _albums.ListGroupKeysAsync(AlbumSortField.Artist, Arg.Any<IReadOnlyCollection<Guid>>(), default)
            .Returns([AlbumKey(album, _beta, 2001, "B")]);

        IReadOnlyDictionary<Guid, ListItemGroup> items = await _service.GroupAlbumsAsync(
            new AlbumListRequest(0, 10),
            [album]);

        items.Should().Equal(new Dictionary<Guid, ListItemGroup> { [album] = ArtistGroup(_beta, "B") });
    }

    [Test]
    public async Task ListArtistGroupsAsync_ByName_GroupsByTheLetterWithTheFiltersOfTheList()
    {
        var userId = Guid.NewGuid();
        var sourceId = Guid.NewGuid();
        _artists.ListGroupKeysAsync(Arg.Any<ArtistListQuery>(), Arg.Any<CancellationToken>()).Returns(
        [
            ArtistKey(_alpha, "Z"),
            ArtistKey(Guid.NewGuid(), "C"),
            ArtistKey(Guid.NewGuid(), "C"),
            ArtistKey(_beta, "#"),
        ]);

        Page<ListGroup> page = await _service.ListArtistGroupsAsync(
            new ArtistListRequest(
                0,
                50,
                Direction: SortDirection.Desc,
                UserId: userId,
                MyMusic: true,
                SourceId: sourceId));

        page.Items.Should().Equal(
            new ListGroup(new ListItemGroup("Z", ListGroupKind.Letter, "Z"), 0, 1),
            new ListGroup(new ListItemGroup("C", ListGroupKind.Letter, "C"), 1, 2),
            new ListGroup(new ListItemGroup("#", ListGroupKind.Letter, "#"), 3, 1));
        await _artists.Received(1).ListGroupKeysAsync(
            new ArtistListQuery(0, 50, ArtistSortField.Name, SortDirection.Desc, null, userId, true, sourceId),
            Arg.Any<CancellationToken>());
    }

    [TestCase(ArtistSortField.FirstSeenAt)]
    [TestCase(ArtistSortField.Relevance)]
    public async Task ListArtistGroupsAsync_SortWithoutGroups_ReturnsAnEmptyPage(ArtistSortField sort)
    {
        Page<ListGroup> page = await _service.ListArtistGroupsAsync(new ArtistListRequest(0, 20, sort, Search: "a"));

        page.Total.Should().Be(0);
        await _artists.DidNotReceiveWithAnyArgs().ListGroupKeysAsync(default(ArtistListQuery)!, default);
    }

    [Test]
    public async Task ListGenreGroupsAsync_ByName_GroupsByTheLetter()
    {
        _tracks.ListGenreGroupKeysAsync(Arg.Any<GenreListQuery>(), Arg.Any<CancellationToken>()).Returns(
        [
            GenreKey(Guid.NewGuid(), "E"),
            GenreKey(Guid.NewGuid(), "E"),
            GenreKey(Guid.NewGuid(), "#"),
        ]);

        Page<ListGroup> page = await _service.ListGenreGroupsAsync(new GenreListRequest(0, 50));

        page.Items.Should().Equal(
            new ListGroup(new ListItemGroup("E", ListGroupKind.Letter, "E"), 0, 2),
            new ListGroup(new ListItemGroup("#", ListGroupKind.Letter, "#"), 2, 1));
    }

    [Test]
    public async Task ListGenreGroupsAsync_ByTrackCount_HasNoGroups()
    {
        Page<ListGroup> page = await _service.ListGenreGroupsAsync(
            new GenreListRequest(0, 50, GenreSortField.TrackCount));

        page.Total.Should().Be(0);
        await _tracks.DidNotReceiveWithAnyArgs().ListGenreGroupKeysAsync(default(GenreListQuery)!, default);
    }

    [Test]
    public async Task GroupGenresAsync_ByName_GivesEveryGenreItsLetter()
    {
        var genre = Guid.NewGuid();
        _tracks.ListGenreGroupKeysAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([GenreKey(genre, "S")]);

        IReadOnlyDictionary<Guid, ListItemGroup> items = await _service.GroupGenresAsync(
            new GenreListRequest(0, 50),
            [genre]);
        IReadOnlyDictionary<Guid, ListItemGroup> byCount = await _service.GroupGenresAsync(
            new GenreListRequest(0, 50, GenreSortField.TrackCount),
            [genre]);

        items[genre].Should().Be(new ListItemGroup("S", ListGroupKind.Letter, "S"));
        byCount.Should().BeEmpty();
    }

    [Test]
    public async Task ListMoodGroupsAsync_ByName_GroupsByTheLetter()
    {
        _tracks.ListMoodGroupKeysAsync(Arg.Any<MoodListQuery>(), Arg.Any<CancellationToken>()).Returns(
        [
            GenreKey(Guid.NewGuid(), "C"),
            GenreKey(Guid.NewGuid(), "H"),
        ]);

        Page<ListGroup> page = await _service.ListMoodGroupsAsync(
            new MoodListRequest(0, 50, Direction: SortDirection.Desc));

        page.Items.Select(group => group.Group.Letter).Should().Equal("C", "H");
        await _tracks.Received(1).ListMoodGroupKeysAsync(
            new MoodListQuery(0, 50, MoodSortField.Name, SortDirection.Desc),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GroupMoodsAsync_ByName_GivesEveryMoodItsLetter()
    {
        var mood = Guid.NewGuid();
        _tracks.ListMoodGroupKeysAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([GenreKey(mood, "#")]);

        IReadOnlyDictionary<Guid, ListItemGroup> items = await _service.GroupMoodsAsync(
            new MoodListRequest(0, 50),
            [mood]);

        items[mood].Should().Be(new ListItemGroup("#", ListGroupKind.Letter, "#"));
    }

    private static GroupKeyRow Track(
        Guid? albumId,
        Guid? artistId,
        Guid? genreId = null,
        int? year = null,
        string? letter = null,
        Guid? id = null)
    {
        return new GroupKeyRow(id ?? Guid.NewGuid(), albumId, artistId, genreId, year, letter);
    }

    private static GroupKeyRow AlbumKey(Guid albumId, Guid? artistId, int? year, string? letter)
    {
        return new GroupKeyRow(albumId, albumId, artistId, null, year, letter);
    }

    private static GroupKeyRow ArtistKey(Guid artistId, string letter)
    {
        return new GroupKeyRow(artistId, null, artistId, null, null, letter);
    }

    private static GroupKeyRow GenreKey(Guid id, string letter)
    {
        return new GroupKeyRow(id, null, null, id, null, letter);
    }

    private static ListItemGroup AlbumGroup(Guid albumId, string? letter)
    {
        return new ListItemGroup($"album:{albumId}", ListGroupKind.Album, letter, Album: Album(albumId));
    }

    private static ListItemGroup ArtistGroup(Guid artistId, string? letter)
    {
        return new ListItemGroup($"artist:{artistId}", ListGroupKind.Artist, letter, Artist: Artist(artistId));
    }

    private static GroupAlbumRow Album(Guid id)
    {
        return new GroupAlbumRow(id, $"Album {id}", _alpha, "Alpha Band", false, id == _firstAlbum);
    }

    private static GroupArtistRow Artist(Guid id)
    {
        return new GroupArtistRow(id, id == _alpha ? "Alpha Band" : "Beta Singer");
    }

    private void GivenTrackKeys(params GroupKeyRow[] rows)
    {
        _tracks.ListGroupKeysAsync(Arg.Any<TrackListQuery>(), Arg.Any<CancellationToken>()).Returns(rows);
    }

    private void GivenAlbumKeys(params GroupKeyRow[] rows)
    {
        _albums.ListGroupKeysAsync(Arg.Any<AlbumListQuery>(), Arg.Any<CancellationToken>()).Returns(rows);
    }
}
