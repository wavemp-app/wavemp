using AwesomeAssertions;
using WaveMP.Core.Radio.Selections;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Radio.Tests.Selections;

/// <summary>
/// The ranking rules of the draw, checked by how often a song comes first over many draws with fixed seeds.
/// </summary>
[TestFixture]
public class RadioPickerTests
{
    private const int Runs = 4000;
    private static readonly double _floor = RadioRules.PersonalFamiliarityFloor;

    private readonly Guid _alpha = Guid.NewGuid();
    private readonly Guid _beta = Guid.NewGuid();

    [Test]
    public void Pick_Always_ChoosesEverySongAtMostOnceAndNoMoreThanTheCount()
    {
        RadioCandidate[] candidates = [.. Enumerable.Range(0, 10).Select(_ => Candidate(_alpha))];

        IReadOnlyList<Guid> some = RadioPicker.Pick(candidates, 4, _floor, [], new Random(1));
        IReadOnlyList<Guid> all = RadioPicker.Pick(candidates, 50, _floor, [], new Random(2));

        some.Should().HaveCount(4).And.OnlyHaveUniqueItems();
        all.Should().BeEquivalentTo(candidates.Select(candidate => candidate.Track.TrackId));
    }

    [Test]
    public void PickWithReasons_Songs_KeepTheReasonOfTheirCandidateOrAreDiscoveries()
    {
        RadioCandidate[] candidates =
            [.. Enumerable.Range(0, 20).Select(_ => Candidate(_alpha) with { Reason = RadioReason.CloseGenre })];

        IReadOnlyList<RadioPick> none = RadioPicker.PickWithReasons(candidates, 20, _floor, [], new Random(1), 0);
        IReadOnlyList<RadioPick> all = RadioPicker.PickWithReasons(candidates, 20, _floor, [], new Random(1), 1);

        none.Should().HaveCount(20).And.OnlyContain(pick => pick.Reason == RadioReason.CloseGenre);
        all.Should().HaveCount(20).And.OnlyContain(pick => pick.Reason == RadioReason.Discovery);
    }

    [Test]
    public void Pick_NoCandidates_ChoosesNothing()
    {
        RadioPicker.Pick([], 5, _floor, [], new Random(1)).Should().BeEmpty();
    }

    [Test]
    public void Pick_MoreRelevantSong_ComesFirstMoreOften()
    {
        RadioCandidate close = Candidate(_alpha, relevance: 1.5);
        RadioCandidate far = Candidate(_beta, relevance: 0.1);

        FirstShare([close, far], close).Should().BeGreaterThan(0.8);
    }

    [Test]
    public void Pick_SongThePersonListensToOften_ComesBeforeOneItNeverPlayed()
    {
        RadioCandidate known = Candidate(_alpha, plays: 12);
        RadioCandidate unknown = Candidate(_beta, plays: 0);

        // The draw of less known songs gives the unknown one a share, but the known one leads clearly.
        FirstShare([known, unknown], known).Should().BeGreaterThan(0.55);
    }

    [Test]
    public void Pick_OftenSkippedSong_ComesLessOftenThanOneNeverSkipped()
    {
        RadioCandidate skipped = Candidate(_alpha, plays: 2, skips: 9);
        RadioCandidate liked = Candidate(_beta, plays: 2);

        FirstShare([skipped, liked], skipped).Should().BeLessThan(0.3);
    }

    [Test]
    public void Pick_FiveStarsAgainstOneStar_PrefersTheFiveStars()
    {
        RadioCandidate five = Candidate(_alpha, plays: 5, rating: 5);
        RadioCandidate one = Candidate(_beta, plays: 5, rating: 1);

        FirstShare([five, one], five).Should().BeGreaterThan(0.8);
    }

    [Test]
    public void Pick_RecentlyPlayedSong_RestsBehindTheOthers()
    {
        RadioCandidate recent = Candidate(_alpha, plays: 5, recentlyPlayed: true);
        RadioCandidate rested = Candidate(_beta, plays: 5);

        FirstShare([recent, rested], recent).Should().BeLessThan(0.25);
    }

    [Test]
    public void Pick_FeedbackOfTheRadio_WeighsTheSong()
    {
        RadioCandidate skippedArtist = Candidate(_alpha, plays: 3, feedback: RadioRules.MinSessionSkipFactor);
        RadioCandidate favoriteArtist = Candidate(_beta, plays: 3, feedback: RadioRules.SessionFavoriteFactor);

        FirstShare([skippedArtist, favoriteArtist], favoriteArtist).Should().BeGreaterThan(0.85);
    }

    [Test]
    public void Pick_ManySongs_KeepsAShareOfLessKnownSongs()
    {
        // Twenty songs the profile knows well and fits perfectly, twenty it hardly knows and fit less.
        RadioCandidate[] known = [.. Enumerable.Range(0, 20).Select(_ => Candidate(_alpha, relevance: 2, plays: 30))];
        RadioCandidate[] fresh = [.. Enumerable.Range(0, 20).Select(_ => Candidate(_beta, relevance: 0.6, plays: 0))];
        HashSet<Guid> freshIds = [.. fresh.Select(candidate => candidate.Track.TrackId)];
        Random random = new(7);
        int picked = 0;
        int freshPicked = 0;
        for (int run = 0; run < 500; run++)
        {
            IReadOnlyList<Guid> songs = RadioPicker.Pick([.. known, .. fresh], 10, _floor, [], random);
            picked += songs.Count;
            freshPicked += songs.Count(freshIds.Contains);
        }

        double share = freshPicked / (double)picked;
        share.Should().BeGreaterThan(RadioRules.DiscoveryShare * 0.8).And.BeLessThan(0.5);
    }

    [Test]
    public void Pick_SongsOfTwoArtists_TakesTurnsMoreOftenThanChance()
    {
        RadioCandidate[] songs =
        [
            .. Enumerable.Range(0, 10).Select(_ => Candidate(_alpha)),
            .. Enumerable.Range(0, 10).Select(_ => Candidate(_beta)),
        ];
        Dictionary<Guid, Guid> artistOf = songs.ToDictionary(
            candidate => candidate.Track.TrackId,
            candidate => candidate.Track.ArtistIds[0]);
        Random random = new(3);
        int changes = 0;
        int pairs = 0;
        for (int run = 0; run < 300; run++)
        {
            IReadOnlyList<Guid> picked = RadioPicker.Pick(songs, 8, _floor, [], random);
            for (int index = 1; index < picked.Count; index++)
            {
                pairs++;
                changes += artistOf[picked[index]] != artistOf[picked[index - 1]] ? 1 : 0;
            }
        }

        // Without the rule about half of the neighbors would change the artist.
        (changes / (double)pairs).Should().BeGreaterThan(0.7);
    }

    [Test]
    public void Pick_LastSongOfTheRadio_MakesTheNextSongTakeTurnsWithIt()
    {
        RadioCandidate same = Candidate(_alpha);
        RadioCandidate other = Candidate(_beta);
        Random random = new(11);
        int otherFirst = 0;
        for (int run = 0; run < Runs; run++)
        {
            otherFirst += RadioPicker.Pick([same, other], 1, _floor, [_alpha], random)[0] == other.Track.TrackId
                ? 1
                : 0;
        }

        (otherFirst / (double)Runs).Should().BeGreaterThan(0.7);
    }

    private static double FirstShare(IReadOnlyList<RadioCandidate> candidates, RadioCandidate target)
    {
        Random random = new(5);
        int first = 0;
        for (int run = 0; run < Runs; run++)
        {
            if (RadioPicker.Pick(candidates, 1, _floor, [], random)[0] == target.Track.TrackId)
            {
                first++;
            }
        }

        return first / (double)Runs;
    }

    private static RadioCandidate Candidate(
        Guid artist,
        double relevance = 1.0,
        int plays = 0,
        int skips = 0,
        int rating = 0,
        bool isFavorite = false,
        double feedback = 1.0,
        bool recentlyPlayed = false)
    {
        return new RadioCandidate(
            new RadioTrackRow(Guid.NewGuid(), [artist], null, null, null, null, true, isFavorite, rating),
            new RadioTrackStats(plays, null, skips),
            relevance,
            feedback,
            recentlyPlayed);
    }
}
