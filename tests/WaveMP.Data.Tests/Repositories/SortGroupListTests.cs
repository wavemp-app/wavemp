using AwesomeAssertions;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Data.Texts;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// The lists sort and group by one and the same normalized key: names that start with symbols, emojis, punctuation
/// or digits, names of only symbols and names in other scripts, in both directions. No group appears twice and "#"
/// is always the last group.
/// </summary>
[TestFixture]
[Category("Integration")]
public class SortGroupListTests : LibraryDatabaseTests
{
    // An emoji, punctuation, digits, symbols only, other scripts and plain names, so every kind of start meets a
    // plain name of the same letter ("Chillout" and "Celine", "Dots" and "Daft").
    private static readonly string[] _names =
    [
        "\ud83c\udfb5 Chillout", "Celine", "!!!", "2Pac", "(What's) Up", "Abba", "\u0416anna", "\u6771\u4eac",
        "...Dots", "\u2665", "zappa", "Daft", "\u00c9lan", "#1 Hits", "\ud83d\ude00",
    ];

    protected override string DatabaseName => "wavemp_tests_data_library_sort_groups";

    private static IEnumerable<SortDirection> Directions => Enum.GetValues<SortDirection>();

    [TestCaseSource(nameof(Directions))]
    public async Task ListAsync_ArtistsByName_GroupsByTheFirstLetterOrDigitOfTheKeyWithOtherLast(
        SortDirection direction)
    {
        await SeedAsync();
        ArtistRepository repository = new(CreateDbContext());
        ArtistListQuery query = new(0, 100, ArtistSortField.Name, direction);

        Page<ArtistRow> list = await repository.ListAsync(query);
        IReadOnlyList<GroupKeyRow> keys = await repository.ListGroupKeysAsync(query);
        IReadOnlyList<GroupKeyRow> ofPage = await new ArtistRepository(CreateDbContext()).ListGroupKeysAsync(
            ArtistSortField.Name,
            [.. list.Items.Select(artist => artist.Id)]);

        string[] names = [.. list.Items.Select(artist => artist.Name)];
        ShouldBeGroupedByName(names, [.. keys.Select(key => key.Letter!)], direction);
        keys.Select(key => key.Id).Should().Equal(list.Items.Select(artist => artist.Id));
        ofPage.Should().BeEquivalentTo(keys);
    }

    [TestCaseSource(nameof(Directions))]
    public async Task ListAsync_AlbumsByTitle_GroupsByTheFirstLetterOrDigitOfTheKeyWithOtherLast(
        SortDirection direction)
    {
        await SeedAsync();
        AlbumListQuery query = new(0, 100, AlbumSortField.Title, direction);

        Page<AlbumRow> list = await new AlbumRepository(CreateDbContext()).ListAsync(query);
        IReadOnlyList<GroupKeyRow> keys = await new AlbumRepository(CreateDbContext()).ListGroupKeysAsync(query);

        ShouldBeGroupedByName(
            [.. list.Items.Select(album => album.Title)],
            [.. keys.Select(key => key.Letter!)],
            direction);
        keys.Select(key => key.Id).Should().Equal(list.Items.Select(album => album.Id));
    }

    [TestCaseSource(nameof(Directions))]
    public async Task ListAsync_AlbumsByArtist_GroupsByTheAlbumArtistWithTheLetterOfItsKey(SortDirection direction)
    {
        await SeedAsync();
        AlbumListQuery query = new(0, 100, AlbumSortField.Artist, direction);

        Page<AlbumRow> list = await new AlbumRepository(CreateDbContext()).ListAsync(query);
        IReadOnlyList<GroupKeyRow> keys = await new AlbumRepository(CreateDbContext()).ListGroupKeysAsync(query);

        ShouldBeGroupedByName(
            [.. list.Items.Select(album => album.ArtistName!)],
            [.. keys.Select(key => key.Letter!)],
            direction);
        ShouldNotRepeat(keys.Select(key => key.ArtistId));
    }

    [TestCaseSource(nameof(Directions))]
    public async Task ListAsync_TracksByTitle_GroupsByTheFirstLetterOrDigitOfTheKeyWithOtherLast(
        SortDirection direction)
    {
        await SeedAsync();
        TrackListQuery query = new(0, 100, TrackSortField.Title, direction);

        Page<TrackRow> list = await new TrackRepository(CreateDbContext()).ListAsync(query);
        IReadOnlyList<GroupKeyRow> keys = await new TrackRepository(CreateDbContext()).ListGroupKeysAsync(query);
        IReadOnlyList<GroupKeyRow> ofPage = await new TrackRepository(CreateDbContext()).ListGroupKeysAsync(
            TrackSortField.Title,
            [.. list.Items.Select(track => track.Id)]);

        ShouldBeGroupedByName(
            [.. list.Items.Select(track => track.Title)],
            [.. keys.Select(key => key.Letter!)],
            direction);
        keys.Select(key => key.Id).Should().Equal(list.Items.Select(track => track.Id));
        ofPage.Should().BeEquivalentTo(keys);
    }

    [TestCase(TrackSortField.AlbumArtist, SortDirection.Asc)]
    [TestCase(TrackSortField.AlbumArtist, SortDirection.Desc)]
    [TestCase(TrackSortField.Album, SortDirection.Asc)]
    [TestCase(TrackSortField.Album, SortDirection.Desc)]
    [TestCase(TrackSortField.Artist, SortDirection.Asc)]
    [TestCase(TrackSortField.Artist, SortDirection.Desc)]
    [TestCase(TrackSortField.Genre, SortDirection.Asc)]
    [TestCase(TrackSortField.Genre, SortDirection.Desc)]
    public async Task ListAsync_TracksByAlbumArtistAndGenre_NoGroupComesBackAndOtherIsLast(
        TrackSortField sort,
        SortDirection direction)
    {
        await SeedAsync();
        TrackListQuery query = new(0, 100, sort, direction);

        Page<TrackRow> list = await new TrackRepository(CreateDbContext()).ListAsync(query);
        IReadOnlyList<GroupKeyRow> keys = await new TrackRepository(CreateDbContext()).ListGroupKeysAsync(query);

        keys.Select(key => key.Id).Should().Equal(list.Items.Select(track => track.Id));
        Func<GroupKeyRow, (Guid?, Guid?)> groupOf = sort switch
        {
            TrackSortField.AlbumArtist or TrackSortField.Album => key =>
                (key.AlbumId, key.AlbumId is null ? key.ArtistId : null),
            TrackSortField.Artist => key => (key.ArtistId, null),
            _ => key => (key.GenreId, null),
        };
        ShouldNotRepeat(keys.Select(groupOf));
        ShouldNotRepeat(keys.Select(key => key.Letter));
        keys[^1].Letter.Should().Be(SortGroups.Other);
    }

    [TestCaseSource(nameof(Directions))]
    public async Task ListGenresAsync_ByName_GroupsByTheFirstLetterOrDigitOfTheKeyWithOtherLast(
        SortDirection direction)
    {
        await SeedAsync();
        GenreListQuery query = new(0, 100, GenreSortField.Name, direction);

        Page<GenreRow> list = await new TrackRepository(CreateDbContext()).ListGenresAsync(query);
        IReadOnlyList<GroupKeyRow> keys = await new TrackRepository(CreateDbContext()).ListGenreGroupKeysAsync(query);
        IReadOnlyList<GroupKeyRow> ofPage = await new TrackRepository(CreateDbContext()).ListGenreGroupKeysAsync(
            [.. list.Items.Select(genre => genre.Id)]);

        ShouldBeGroupedByName(
            [.. list.Items.Select(genre => genre.Name)],
            [.. keys.Select(key => key.Letter!)],
            direction);
        keys.Select(key => key.Id).Should().Equal(list.Items.Select(genre => genre.Id));
        ofPage.Should().BeEquivalentTo(keys);
    }

    [TestCaseSource(nameof(Directions))]
    public async Task ListMoodsAsync_ByName_GroupsByTheFirstLetterOrDigitOfTheKeyWithOtherLast(
        SortDirection direction)
    {
        await SeedAsync();
        MoodListQuery query = new(0, 100, MoodSortField.Name, direction);

        Page<MoodRow> list = await new TrackRepository(CreateDbContext()).ListMoodsAsync(query);
        IReadOnlyList<GroupKeyRow> keys = await new TrackRepository(CreateDbContext()).ListMoodGroupKeysAsync(query);
        IReadOnlyList<GroupKeyRow> ofPage = await new TrackRepository(CreateDbContext()).ListMoodGroupKeysAsync(
            [.. list.Items.Select(mood => mood.Id)]);

        ShouldBeGroupedByName(
            [.. list.Items.Select(mood => mood.Name)],
            [.. keys.Select(key => key.Letter!)],
            direction);
        keys.Select(key => key.Id).Should().Equal(list.Items.Select(mood => mood.Id));
        ofPage.Should().BeEquivalentTo(keys);
    }

    [Test]
    public async Task SaveChangesAsync_RenamedTrack_TakesTheSortKeysOfTheNewTitle()
    {
        LibrarySeed seed = new();
        Track track = seed.Track("Zebra");
        await SaveAsync(seed);

        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            Track stored = await dbContext.Tracks.FindAsync(track.Id) ?? throw new InvalidOperationException();
            stored.Title = "\ud83c\udfb5 Chillout";
            await dbContext.SaveChangesAsync();
        }

        Track renamed = await CreateDbContext().Tracks.FindAsync(track.Id) ?? throw new InvalidOperationException();
        renamed.NormalizedTitle.Should().Be("chillout");
        renamed.SortGroup.Should().Be("C");
    }

    /// <summary>
    /// The groups of a list sorted by name: every item has the group of its name, no group comes back after another
    /// group, "#" is the last group and the other groups are in the order of the direction.
    /// </summary>
    private static void ShouldBeGroupedByName(string[] names, string[] letters, SortDirection direction)
    {
        letters.Should().Equal(names.Select(SortGroups.OfName));
        ShouldNotRepeat(letters);
        letters[^1].Should().Be(SortGroups.Other);

        string[] latin = [.. letters.Distinct().Where(letter => letter.Length == 1 && char.IsAscii(letter[0]))];
        string[] expected = [.. latin.Where(letter => letter != SortGroups.Other).Order(StringComparer.Ordinal)];
        if (direction == SortDirection.Desc)
        {
            Array.Reverse(expected);
        }

        latin.Should().Equal([.. expected, SortGroups.Other]);
    }

    private static void ShouldNotRepeat<TKey>(IEnumerable<TKey> keys)
    {
        List<TKey> starts = [];
        foreach (TKey key in keys)
        {
            if (starts.Count == 0 || !EqualityComparer<TKey>.Default.Equals(starts[^1], key))
            {
                starts.Add(key);
            }
        }

        starts.Should().OnlyHaveUniqueItems();
    }

    /// <summary>
    /// One artist, one album of the artist, one track on the album and one track without album per name, the tracks
    /// with a genre and a mood of the name.
    /// </summary>
    private async Task SeedAsync()
    {
        LibrarySeed seed = new();
        foreach (string name in _names)
        {
            Artist artist = seed.Artist(name);
            Album album = seed.Album(name, artist);
            seed.Track(name, artist, album, genre: name, mood: name);
            seed.Track(name, artist, genre: name, mood: name);
        }

        await SaveAsync(seed);
    }
}
