using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// Possible duplicates by the same artist and normalized title with a tolerance for the duration, the filter of the
/// review inbox by them, and the songs marked as "not the same song", which are never suggested again.
/// </summary>
[TestFixture]
[Category("Integration")]
public class TrackDuplicateRepositoryTests : LibraryDatabaseTests
{
    private static readonly TimeSpan _tolerance = TimeSpan.FromSeconds(5);

    protected override string DatabaseName => "wavemp_tests_data_track_duplicates";

    [Test]
    public async Task ListDuplicatesAsync_Song_FindsTheSameArtistAndNormalizedTitleWithinTheTolerance()
    {
        Songs songs = await SeedAsync();

        Page<TrackDuplicateRow> page = await CreateRepository().ListDuplicatesAsync(songs.Audio.Id, _tolerance, 0, 50);

        page.Items.Select(row => row.TrackId).Should().BeEquivalentTo([songs.Video.Id, songs.Spelled.Id]);
        TrackDuplicateRow video = page.Items.Single(row => row.TrackId == songs.Video.Id);
        (video.Title, video.ArtistName, video.HasAudio, video.HasVideo, video.Origin)
            .Should().Be(("Blood in the Cut", "K.Flay", false, true, (TrackDistinctionOrigin?)null));
    }

    [Test]
    public async Task ListDuplicatesAsync_SongWithoutDuration_HasNone()
    {
        LibrarySeed seed = new();
        Artist artist = seed.Artist("Band");
        Track song = seed.Track("Song", artist);
        seed.Track("Song", artist, duration: TimeSpan.FromMinutes(3));
        await SaveAsync(seed);

        (await CreateRepository().ListDuplicatesAsync(song.Id, _tolerance, 0, 50)).Total.Should().Be(0);
    }

    [Test]
    public async Task AddDistinctionAsync_Pair_HidesTheSuggestionAndRemovesTheProblemOfTheCheck()
    {
        Songs songs = await SeedAsync();
        await using (WaveMpDbContext seedContext = CreateDbContext())
        {
            seedContext.LibraryIssues.Add(new LibraryIssue
            {
                Id = Guid.CreateVersion7(),
                Type = LibraryIssueType.PossibleDuplicate,
                TrackId = songs.Video.Id,
                RelatedTrackId = songs.Audio.Id,
                DetectedAt = LibrarySeed.DefaultTime,
            });
            await seedContext.SaveChangesAsync();
        }

        TrackDuplicateRepository repository = CreateRepository();
        DateTimeOffset now = LibrarySeed.DefaultTime.AddDays(3);

        (await repository.AddDistinctionAsync(songs.Video.Id, songs.Audio.Id, TrackDistinctionOrigin.Dismissed, now))
            .Should().BeTrue();
        (await repository.AddDistinctionAsync(songs.Audio.Id, songs.Video.Id, TrackDistinctionOrigin.Split, now))
            .Should().BeFalse();

        (await repository.ListDuplicatesAsync(songs.Audio.Id, _tolerance, 0, 50)).Items
            .Select(row => row.TrackId).Should().Equal(songs.Spelled.Id);
        TrackDuplicateRow marked = (await repository.ListDistinctionsAsync(songs.Audio.Id, 0, 50)).Items.Single();
        (marked.TrackId, marked.Origin, marked.MarkedAt)
            .Should().Be((songs.Video.Id, (TrackDistinctionOrigin?)TrackDistinctionOrigin.Dismissed, now));
        (await repository.ListDistinctionPairsAsync()).Should().Equal(
            TrackDistinction.Order(songs.Audio.Id, songs.Video.Id));
        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.LibraryIssues.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task RemoveDistinctionAsync_MarkedPair_SuggestsTheSongAgain()
    {
        Songs songs = await SeedAsync();
        TrackDuplicateRepository repository = CreateRepository();
        await repository.AddDistinctionAsync(
            songs.Audio.Id,
            songs.Video.Id,
            TrackDistinctionOrigin.Dismissed,
            LibrarySeed.DefaultTime);

        (await repository.RemoveDistinctionAsync(songs.Video.Id, songs.Audio.Id)).Should().BeTrue();
        (await repository.RemoveDistinctionAsync(songs.Video.Id, songs.Audio.Id)).Should().BeFalse();

        (await repository.ListDuplicatesAsync(songs.Audio.Id, _tolerance, 0, 50)).Total.Should().Be(2);
        (await repository.ListDistinctionsAsync(songs.Audio.Id, 0, 50)).Total.Should().Be(0);
    }

    [Test]
    public async Task ListAsyncOfTheReviewInbox_PossibleDuplicates_ListsOnlySongsWithADuplicate()
    {
        Songs songs = await SeedAsync();
        await CreateRepository().AddDistinctionAsync(
            songs.Audio.Id,
            songs.Spelled.Id,
            TrackDistinctionOrigin.Dismissed,
            LibrarySeed.DefaultTime);
        TrackReviewRepository reviews = new(CreateDbContext());

        Page<Projections.TrackReviewRow> page = await reviews.ListAsync(new TrackReviewListQuery(
            0,
            50,
            TrackReviewSortField.Title,
            SortDirection.Asc,
            DuplicateTolerance: _tolerance));

        page.Items.Select(row => row.TrackId)
            .Should().BeEquivalentTo([songs.Audio.Id, songs.Video.Id], "the other spelling is marked as another song");
    }

    private TrackDuplicateRepository CreateRepository()
    {
        return new TrackDuplicateRepository(CreateDbContext());
    }

    /// <summary>
    /// An audio song, a video of it with another file name, a third song with the title spelled otherwise, and songs
    /// that are no duplicates: a live version, a song of another artist and a song of another media source.
    /// </summary>
    private async Task<Songs> SeedAsync()
    {
        LibrarySeed seed = new();
        Artist artist = seed.Artist("K.Flay");
        Artist other = seed.Artist("Other Band");
        MediaSource source = seed.Source();
        var length = TimeSpan.FromSeconds(200);
        Track audio = seed.Track("Blood in the Cut", artist, duration: length);
        Track video = seed.Track(
            "Blood in the Cut",
            artist,
            duration: length + TimeSpan.FromSeconds(4),
            hasAudio: false,
            hasVideo: true);
        Track spelled = seed.Track("Blood In The Cut!", artist, duration: length - TimeSpan.FromSeconds(2));
        seed.Track("Blood in the Cut", artist, duration: length + TimeSpan.FromSeconds(40));
        seed.Track("Blood in the Cut", other, duration: length);
        seed.Track("Blood in the Cut", artist, duration: length, source: source);
        await SaveAsync(seed);
        return new Songs(audio, video, spelled);
    }

    private sealed record Songs(Track Audio, Track Video, Track Spelled);
}
