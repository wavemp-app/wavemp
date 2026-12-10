using AwesomeAssertions;
using WaveMP.Core.Metadata.Matches;

namespace WaveMP.Core.Metadata.Tests.Matches;

[TestFixture]
public class SongMatcherTests
{
    [TestCase("Blood in the Cut", "K.Flay", "Blood In The Cut", "K Flay")]
    [TestCase("Get the Party Started", "P!nk", "Get the Party Started", "Pink")]
    [TestCase("Café del Mar", "Energy 52", "Cafe Del Mar", "Energy52")]
    [TestCase("Lose Yourself", "Eminem", "Lose Yourself", "Eminem feat. Nobody")]
    [TestCase("Get Lucky", "Daft Punk, Pharrell Williams", "Get Lucky", "Pharrell Williams")]
    public void Compare_SameTitleAndArtistInOtherSpelling_IsExact(
        string wantedTitle,
        string wantedArtist,
        string title,
        string artist)
    {
        SongMatch match = SongMatcher.Compare(Keys(wantedTitle, wantedArtist), Keys(title, artist));

        match.Kind.Should().Be(SongMatchKind.Exact);
        match.Score.Should().Be(100);
    }

    [Test]
    public void Compare_AlbumAndDurationKnownOnBothSides_MustAgree()
    {
        SongKeys wanted = Keys("Song", "Artist", "Album (Deluxe Edition)", TimeSpan.FromSeconds(200));

        SongMatcher.Compare(wanted, Keys("Song", "Artist", "Album", TimeSpan.FromSeconds(202))).Kind
            .Should().Be(SongMatchKind.Exact);
        SongMatcher.Compare(wanted, Keys("Song", "Artist", null, null)).Kind.Should().Be(SongMatchKind.Exact);
        SongMatcher.Compare(wanted, Keys("Song", "Artist", "Live in Berlin", TimeSpan.FromSeconds(200))).Kind
            .Should().Be(SongMatchKind.Possible);
        SongMatcher.Compare(wanted, Keys("Song", "Artist", "Album", TimeSpan.FromSeconds(260))).Kind
            .Should().Be(SongMatchKind.Possible);
    }

    [TestCase("Song (Radio Edit)", "Artist", "Song", "Artist")]
    [TestCase("Somethng", "Artist", "Something", "Artist")]
    [TestCase("Something", "Artst", "Something", "Artist")]
    [TestCase("Something", null, "Something", "Artist")]
    public void Compare_SimilarButNotCertainlyTheSame_IsPossible(
        string wantedTitle,
        string? wantedArtist,
        string title,
        string artist)
    {
        SongMatch match = SongMatcher.Compare(Keys(wantedTitle, wantedArtist), Keys(title, artist));

        match.Kind.Should().Be(SongMatchKind.Possible);
        match.Score.Should().BeInRange(1, 99);
    }

    [TestCase("Something", "Artist", "Anything Else", "Artist")]
    [TestCase("Something", "Artist", "Something", "Somebody Different")]
    [TestCase("", "Artist", "Something", "Artist")]
    public void Compare_DifferentSongs_IsNone(string wantedTitle, string wantedArtist, string title, string artist)
    {
        SongMatcher.Compare(Keys(wantedTitle, wantedArtist), Keys(title, artist)).Kind
            .Should().Be(SongMatchKind.None);
    }

    [Test]
    public void Best_SeveralExactSongs_PrefersTheAlbumThenTheDurationThenAudio()
    {
        SongKeys wanted = Keys("Song", "Artist", "Album", TimeSpan.FromSeconds(180));
        (string Name, SongKeys Keys, bool Audio)[] songs =
        [
            ("other album", Keys("Song", "Artist", null, TimeSpan.FromSeconds(180)), true),
            ("video", Keys("Song", "Artist", "Album", TimeSpan.FromSeconds(181)), false),
            ("audio", Keys("Song", "Artist", "Album", TimeSpan.FromSeconds(181)), true),
            ("near match", Keys("Song (Live)", "Artist", "Album", TimeSpan.FromSeconds(180)), true),
        ];

        SongChoice<(string Name, SongKeys Keys, bool Audio)> choice = SongMatcher.Best(
            wanted,
            songs,
            song => song.Keys,
            song => song.Audio);

        choice.HasExact.Should().BeTrue();
        choice.Exact.Name.Should().Be("audio");
        choice.Possible.Should().BeEmpty();
    }

    [Test]
    public void Best_WithoutExactSong_ReturnsThePossibleSongsTheMostSimilarFirst()
    {
        SongKeys wanted = Keys("Song", "Artist", "Album", TimeSpan.FromSeconds(180));
        string[] songs = ["Song (Live)", "Sang", "Unrelated"];

        SongChoice<string> choice = SongMatcher.Best(
            wanted,
            songs,
            title => Keys(title, "Artist", "Album", TimeSpan.FromSeconds(180)),
            _ => true,
            maxPossible: 1);

        choice.HasExact.Should().BeFalse();
        choice.Possible.Should().ContainSingle().Which.Song.Should().Be("Song (Live)");
    }

    [Test]
    public void SongKeys_TitleWithAdditions_KnowsItsBaseTitleAndSymbolVariants()
    {
        var keys = SongKeys.Of(new SongValues("P!nk Song - Remastered 2011", ["Earth, Wind & Fire"], null, null));

        keys.Title.Should().Be("pnksongremastered2011");
        keys.BaseTitle.Should().Be("pnksong");
        keys.Titles.Should().Contain(["pnksongremastered2011", "pinksongremastered2011"]);
        keys.Artists.Should().Contain(["earthwindfire", "earth", "wind", "fire"]);
        keys.FirstArtist.Should().NotBeNull();
    }

    [Test]
    public void CompareFields_ValuesInOtherSpelling_AgreeAsTheMatchRulesSay()
    {
        SongKeys wanted = Keys("Get the Party Started", "P!nk", "Album (Deluxe Edition)", TimeSpan.FromSeconds(200));

        SongComparison comparison = SongMatcher.CompareFields(
            wanted,
            Keys("Get The Party Started", "Pink", "Album", TimeSpan.FromSeconds(203)));

        comparison.Should().Be(new SongComparison(
            SongFieldAgreement.Same,
            SongFieldAgreement.Same,
            SongFieldAgreement.Same,
            SongFieldAgreement.Same));
    }

    [Test]
    public void CompareFields_DifferentValues_AreDifferent()
    {
        SongKeys wanted = Keys("Song (Radio Edit)", "Artist", "Album", TimeSpan.FromSeconds(200));

        SongComparison comparison = SongMatcher.CompareFields(
            wanted,
            Keys("Song", "Other Artist", "Live in Berlin", TimeSpan.FromSeconds(204)));

        comparison.Should().Be(new SongComparison(
            SongFieldAgreement.Different,
            SongFieldAgreement.Different,
            SongFieldAgreement.Different,
            SongFieldAgreement.Different));
    }

    [Test]
    public void CompareFields_ValueMissingOnOneSide_IsUnknown()
    {
        SongComparison comparison = SongMatcher.CompareFields(
            Keys("Song", null, "Album", null),
            Keys("Song", "Artist", null, TimeSpan.FromSeconds(200)));

        comparison.Title.Should().Be(SongFieldAgreement.Same);
        comparison.Artist.Should().Be(SongFieldAgreement.Unknown);
        comparison.Album.Should().Be(SongFieldAgreement.Unknown);
        comparison.Duration.Should().Be(SongFieldAgreement.Unknown);
    }

    [Test]
    public void CompareFields_OneOfSeveralArtistsAgrees_IsSame()
    {
        SongComparison comparison = SongMatcher.CompareFields(
            Keys("Get Lucky", "Daft Punk, Pharrell Williams"),
            SongKeys.Of(new SongValues("Get Lucky", ["Pharrell Williams"], null, null)));

        comparison.Artist.Should().Be(SongFieldAgreement.Same);
    }

    private static SongKeys Keys(string title, string? artist, string? album = null, TimeSpan? duration = null)
    {
        return SongKeys.Of(new SongValues(title, artist is null ? [] : [artist], album, duration));
    }
}
