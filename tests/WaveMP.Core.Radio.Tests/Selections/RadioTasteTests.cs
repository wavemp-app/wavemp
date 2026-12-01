using AwesomeAssertions;
using WaveMP.Core.Radio.Selections;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Radio.Tests.Selections;

[TestFixture]
public class RadioTasteTests
{
    private readonly Guid _alpha = Guid.NewGuid();
    private readonly Guid _beta = Guid.NewGuid();
    private readonly Guid _rock = Guid.NewGuid();
    private readonly Guid _pop = Guid.NewGuid();
    private readonly Guid _calm = Guid.NewGuid();

    [Test]
    public void Relevance_EmptyTaste_IsTheBaseForEverySong()
    {
        RadioTaste taste = new();
        taste.Normalize();

        taste.IsEmpty.Should().BeTrue();
        taste.Relevance(Song(_alpha, _rock, _calm, 1999)).Should().Be(RadioRules.BaseRelevance);
    }

    [Test]
    public void Relevance_SongOfTheSameArtistGenreMoodAndDecade_CountsEveryPart()
    {
        RadioTaste taste = new();
        taste.AddTrack(Song(_alpha, _rock, _calm, 1995), 1.0);
        taste.Normalize();

        double relevance = taste.Relevance(Song(_alpha, _rock, _calm, 1999));

        relevance.Should().BeApproximately(
            RadioRules.BaseRelevance + RadioRules.ArtistWeight + RadioRules.GenreWeight + RadioRules.MoodWeight
                + RadioRules.DecadeWeight,
            1e-9);
    }

    [Test]
    public void Relevance_StrongerArtist_RanksHigherThanAWeakerOne()
    {
        RadioTaste taste = new();
        taste.AddTrack(Song(_alpha, _rock), 3.0);
        taste.AddTrack(Song(_beta, _rock), 1.0);
        taste.Normalize();

        taste.Relevance(Song(_alpha, _rock)).Should().BeGreaterThan(taste.Relevance(Song(_beta, _rock)));
        taste.TopArtists(1).Should().Equal(_alpha);
    }

    [Test]
    public void Relevance_RelatedArtist_CountsItsShareOnly()
    {
        RadioTaste taste = new();
        taste.AddArtist(_alpha, 1.0);
        taste.AddRelatedArtist(_beta, 1.0);
        taste.Normalize();

        taste.Relevance(Song(_beta)).Should().BeApproximately(
            RadioRules.BaseRelevance + (RadioRules.RelatedArtistShare * RadioRules.ArtistWeight),
            1e-9);
        taste.TopRelatedArtists(5).Should().Equal(_beta);
    }

    [Test]
    public void Relevance_NeighborSong_CountsTheNeighborWeight()
    {
        RadioTaste taste = new();
        RadioTrackRow neighbor = Song(_beta, _pop);
        taste.AddNeighbor(neighbor.TrackId, 2.0);
        taste.Normalize();

        taste.Relevance(neighbor).Should().BeApproximately(
            RadioRules.BaseRelevance + RadioRules.NeighborWeight,
            1e-9);
    }

    [Test]
    public void Relevance_NextDecade_CountsHalf()
    {
        RadioTaste taste = new();
        taste.AddTrack(Song(null, null, null, 1995), 1.0);
        taste.Normalize();

        taste.Relevance(Song(null, null, null, 2003)).Should().BeApproximately(
            RadioRules.BaseRelevance + (RadioRules.DecadeWeight * 0.5),
            1e-9);
    }

    private static RadioTrackRow Song(Guid? artist, Guid? genre = null, Guid? mood = null, int? year = null)
    {
        return new RadioTrackRow(
            Guid.NewGuid(),
            artist is { } id ? [id] : [],
            null,
            genre,
            mood,
            year,
            true,
            false,
            0);
    }
}
