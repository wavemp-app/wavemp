using System.Globalization;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// The random selections of songs in the database: never a song with the thumbs down of the profile, the stars weigh
/// the choice, every song at most once. The distribution is checked with a synthetic library and many draws. The draws
/// are the same in every run: the songs of the synthetic library have fixed ids, and the tests pass seeds from a
/// generator with a fixed seed (<see cref="RandomSeeds"/>), which decide the order of a draw together with the ids,
/// whatever plan or connection the database uses. A wrong selection therefore fails every run, a correct one never.
/// </summary>
[TestFixture]
[Category("Integration")]
public class RandomSelectionTests : LibraryDatabaseTests
{
    private const int SongsPerKind = 10;

    /// <summary>
    /// The seed of the generator of the seeds of the draws.
    /// </summary>
    private const int DrawSeed = 176;

    /// <summary>
    /// Standard deviations a share of the draws may lie from its expected share: a correct selection misses this
    /// bound with a probability of less than one in a million, so the fixed draws do not have to be picked to pass.
    /// </summary>
    private const double MaxDeviations = 5;

    protected override string DatabaseName => "wavemp_tests_data_random_selection";

    [Test]
    public async Task Weighted_ManyDraws_ChoosesBySharesOfTheWeightsAndNeverADislikedSong()
    {
        SyntheticLibrary library = await SeedSyntheticLibraryAsync();
        await using WaveMpDbContext dbContext = CreateDbContext();
        var counts = library.KindOf.Values.Distinct().ToDictionary(kind => kind, _ => 0);
        RandomSeeds seeds = FixedSeeds();
        const int Draws = 3000;

        for (int draw = 0; draw < Draws; draw++)
        {
            Guid id = await RandomSelection
                .Weighted(dbContext.Tracks.AsNoTracking(), dbContext, library.User.Id, seeds.Next())
                .Select(track => track.Id)
                .FirstAsync();
            counts[library.KindOf[id]]++;
        }

        // Ten songs of each kind; weights 1 (no rating, 3 stars), 0.25, 0.5, 1.5, 2 and 1.5 for a favorite.
        const double Total = SongsPerKind * (1 + 0.25 + 0.5 + 1 + 1.5 + 2 + 1.5);
        counts["disliked"].Should().Be(0);
        ShareShouldMatch(counts, "unrated", SongsPerKind * 1 / Total, Draws);
        ShareShouldMatch(counts, "1", SongsPerKind * 0.25 / Total, Draws);
        ShareShouldMatch(counts, "2", SongsPerKind * 0.5 / Total, Draws);
        ShareShouldMatch(counts, "3", SongsPerKind * 1 / Total, Draws);
        ShareShouldMatch(counts, "4", SongsPerKind * 1.5 / Total, Draws);
        ShareShouldMatch(counts, "5", SongsPerKind * 2 / Total, Draws);
        ShareShouldMatch(counts, "favorite", SongsPerKind * 1.5 / Total, Draws);

        // The expected shares lie more than five standard deviations of their difference apart.
        counts["5"].Should().BeGreaterThan(counts["4"]);
        counts["4"].Should().BeGreaterThan(counts["3"]);
        counts["3"].Should().BeGreaterThan(counts["2"]);
        counts["2"].Should().BeGreaterThan(counts["1"]);
    }

    [Test]
    public async Task ListRandomAsync_AllSongs_ReturnsEverySongOnceExceptTheDislikedOnes()
    {
        SyntheticLibrary library = await SeedSyntheticLibraryAsync();

        Page<TrackRow> page = await new TrackRepository(CreateDbContext()).ListRandomAsync(
            new RandomTrackQuery(library.User.Id, 100));

        List<Guid> expected = [.. library.KindOf.Where(pair => pair.Value != "disliked").Select(pair => pair.Key)];
        page.Total.Should().Be(expected.Count);
        page.Items.Select(row => row.Id).Should().BeEquivalentTo(expected);
        page.Items.Should().OnlyContain(row => !row.IsDisliked);
        page.Items.Where(row => library.KindOf[row.Id] == "favorite").Should().OnlyContain(row => row.IsFavorite);
    }

    [Test]
    public async Task ListRandomAsync_DislikedByAnotherProfile_IsChosenForThisOne()
    {
        SyntheticLibrary library = await SeedSyntheticLibraryAsync();
        LibrarySeed seed = new();
        User other = seed.User();
        await SaveAsync(seed);

        Page<TrackRow> page = await new TrackRepository(CreateDbContext()).ListRandomAsync(
            new RandomTrackQuery(other.Id, 100));

        page.Total.Should().Be(library.KindOf.Count);
        page.Items.Should().HaveCount(library.KindOf.Count);
    }

    [Test]
    public async Task ListRandomAsync_FewerThanTheLibrary_ReturnsTheLimitAndCountsAll()
    {
        SyntheticLibrary library = await SeedSyntheticLibraryAsync();

        Page<TrackRow> page = await new TrackRepository(CreateDbContext()).ListRandomAsync(
            new RandomTrackQuery(library.User.Id, 7));

        page.Items.Should().HaveCount(7).And.OnlyHaveUniqueItems(row => row.Id);
        page.Total.Should().Be(SongsPerKind * 7);
        page.Offset.Should().Be(0);
        page.Limit.Should().Be(7);
    }

    [Test]
    public async Task ListRandomAsync_StandardLibrary_ChoosesOnlySongsWithAudioOfTheFilters()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Favorite(user, library.Ballad);
        seed.Rating(user, library.Opening, 1);
        seed.Dislike(user, library.Duet);
        await SaveAsync(seed);
        TrackRepository repository = new(CreateDbContext());

        Page<TrackRow> all = await repository.ListRandomAsync(new RandomTrackQuery(user.Id, 100));
        Page<TrackRow> myMusic = await repository.ListRandomAsync(new RandomTrackQuery(user.Id, 100, MyMusic: true));

        all.Items.Select(row => row.Id).Should().BeEquivalentTo(
        [
            library.Opening.Id, library.Closing.Id, library.Ballad.Id, library.HitOne.Id, library.HitTwo.Id,
            library.LooseSong.Id,
        ]);
        myMusic.Items.Select(row => row.Id).Should().BeEquivalentTo([library.Opening.Id, library.Ballad.Id]);
    }

    [Test]
    public async Task SubsonicListRandomTrackIdsAsync_ManyDraws_NeverChoosesADislikedSong()
    {
        SyntheticLibrary library = await SeedSyntheticLibraryAsync();
        LibrarySeed seed = new();
        User other = seed.User();
        await SaveAsync(seed);
        Guid[] disliked = [.. library.KindOf.Where(pair => pair.Value == "disliked").Select(pair => pair.Key)];

        HashSet<Guid> chosen = await DrawSubsonicSongsAsync(library.User.Id);
        HashSet<Guid> chosenForOther = await DrawSubsonicSongsAsync(other.Id);

        chosen.Should().NotContain(disliked);
        // The same draws for a profile without the thumbs down reach these songs (each of them in 50 draws with a
        // chance of about 1 - 0.77^50), so only the thumbs down keeps them out above.
        chosenForOther.Should().Contain(disliked);
    }

    [Test]
    public async Task SubsonicListRandomTrackIdsAsync_SameSeeds_DrawsTheSameSongsAndNewSeedsOthers()
    {
        SyntheticLibrary library = await SeedSyntheticLibraryAsync();
        SubsonicRandomTrackQuery query = new(library.User.Id, 20);
        SubsonicRepository first = new(CreateDbContext(), FixedSeeds());
        SubsonicRepository second = new(CreateDbContext(), FixedSeeds());

        IReadOnlyList<Guid> firstDraw = await first.ListRandomTrackIdsAsync(query);
        IReadOnlyList<Guid> repeated = await second.ListRandomTrackIdsAsync(query);
        IReadOnlyList<Guid> nextDraw = await first.ListRandomTrackIdsAsync(query);

        repeated.Should().Equal(firstDraw);
        nextDraw.Should().NotEqual(firstDraw);
    }

    [Test]
    public async Task SubsonicListRandomTrackIdsAsync_MoreThanTheLibrary_ReturnsEverySongOnceExceptTheDislikedOnes()
    {
        SyntheticLibrary library = await SeedSyntheticLibraryAsync();

        IReadOnlyList<Guid> ids = await new SubsonicRepository(CreateDbContext()).ListRandomTrackIdsAsync(
            new SubsonicRandomTrackQuery(library.User.Id, 100));

        ids.Should().OnlyHaveUniqueItems();
        ids.Should().BeEquivalentTo(library.KindOf.Where(pair => pair.Value != "disliked").Select(pair => pair.Key));
    }

    /// <summary>
    /// The seeds of the draws, the same in every run.
    /// </summary>
    private static RandomSeeds FixedSeeds()
    {
        return new RandomSeeds(new Random(DrawSeed));
    }

    /// <summary>
    /// The songs of 50 random draws of 20 songs for Subsonic clients with <see cref="FixedSeeds"/>, each draw with 20
    /// different songs.
    /// </summary>
    private async Task<HashSet<Guid>> DrawSubsonicSongsAsync(Guid userId)
    {
        SubsonicRepository repository = new(CreateDbContext(), FixedSeeds());
        HashSet<Guid> chosen = [];
        for (int draw = 0; draw < 50; draw++)
        {
            IReadOnlyList<Guid> ids = await repository.ListRandomTrackIdsAsync(
                new SubsonicRandomTrackQuery(userId, 20));
            ids.Should().HaveCount(20).And.OnlyHaveUniqueItems();
            chosen.UnionWith(ids);
        }

        return chosen;
    }

    /// <summary>
    /// The share of a kind in the draws lies within <see cref="MaxDeviations"/> standard deviations of the binomial
    /// distribution around its expected share.
    /// </summary>
    private static void ShareShouldMatch(Dictionary<string, int> counts, string kind, double expected, int draws)
    {
        double share = (double)counts[kind] / draws;
        double tolerance = MaxDeviations * Math.Sqrt(expected * (1 - expected) / draws);
        share.Should().BeApproximately(
            expected,
            tolerance,
            "the songs of kind {0} carry that share of the weights",
            kind);
    }

    /// <summary>
    /// Ten songs of every kind for one profile: without rating, 1 to 5 stars, favorite without rating and with the
    /// thumbs down. The songs have the same ids in every run, so the same seeds draw the same songs.
    /// </summary>
    private async Task<SyntheticLibrary> SeedSyntheticLibraryAsync()
    {
        LibrarySeed seed = new();
        User user = seed.User();
        Artist artist = seed.Artist("Synthetic");
        Dictionary<Guid, string> kindOf = [];
        string[] kinds = ["unrated", "1", "2", "3", "4", "5", "favorite", "disliked"];
        foreach (string kind in kinds)
        {
            for (int number = 0; number < SongsPerKind; number++)
            {
                Track track = seed.Track($"{kind} {number}", artist, id: FixedId(kindOf.Count));
                kindOf[track.Id] = kind;
                switch (kind)
                {
                    case "favorite":
                        seed.Favorite(user, track);
                        break;
                    case "disliked":
                        seed.Dislike(user, track);
                        break;
                    case not "unrated":
                        seed.Rating(user, track, int.Parse(kind, CultureInfo.InvariantCulture));
                        break;
                }
            }
        }

        await SaveAsync(seed);
        await AnalyzeAsync();
        return new SyntheticLibrary(user, kindOf);
    }

    /// <summary>
    /// The id of the song with the number in the synthetic library, the same in every run.
    /// </summary>
    private static Guid FixedId(int number)
    {
        return Guid.Parse($"00000000-0000-7000-8000-{number:D12}", CultureInfo.InvariantCulture);
    }

    private sealed record SyntheticLibrary(User User, IReadOnlyDictionary<Guid, string> KindOf);
}
