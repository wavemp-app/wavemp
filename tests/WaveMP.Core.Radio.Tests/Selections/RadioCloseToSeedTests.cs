using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Radio.Selections;
using WaveMP.Core.Radio.Stations;
using Song = WaveMP.Core.Radio.Tests.Selections.FakeRadioRepository.Song;

namespace WaveMP.Core.Radio.Tests.Selections;

/// <summary>
/// The radio of an artist stays close to its seed, with a library of clearly separated genres: the seed (an
/// industrial metal band), two artists of close genres (Hard Rock, Alternative Metal), three of far genres (Alternative
/// Pop, Alternative, Jazz) and one whose songs are tagged "Music", a placeholder genre the scan stores as no genre. The
/// profile heard the far and the "Music" songs often together with the seed and keeps them in a playlist with it.
/// </summary>
[TestFixture]
public class RadioCloseToSeedTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _seed = Guid.NewGuid();
    private readonly Guid _hardRock = Guid.NewGuid();
    private readonly Guid _alternativeMetal = Guid.NewGuid();
    private readonly Guid _alternativePop = Guid.NewGuid();
    private readonly Guid _alternative = Guid.NewGuid();
    private readonly Guid _jazz = Guid.NewGuid();
    private readonly Guid _music = Guid.NewGuid();
    private FakeRadioRepository _repository = null!;
    private HashSet<Guid> _far = null!;
    private HashSet<Guid> _close = null!;
    private HashSet<Guid> _unknown = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeRadioRepository();
        Guid industrialMetal = _repository.Genre("industrialmetal");
        Guid metal = _repository.Genre("metal");
        Guid hardRock = _repository.Genre("hardrock");
        Guid alternativeMetal = _repository.Genre("alternativemetal");
        Guid alternativePop = _repository.Genre("alternativepop");
        Guid alternative = _repository.Genre("alternative");
        Guid jazz = _repository.Genre("jazz");
        for (int index = 0; index < 10; index++)
        {
            _repository.Add(_seed, index < 8 ? industrialMetal : metal, year: 2001);
            _repository.Add(_hardRock, hardRock, year: 1988);
            _repository.Add(_alternativeMetal, alternativeMetal, year: 2003);
            _repository.Add(_alternativePop, alternativePop, year: 2019);
            _repository.Add(_alternative, alternative, year: 2001);
            _repository.Add(_jazz, jazz, year: 1961);
            _repository.Add(_music, genre: null, year: 2001);
        }

        _far = [.. SongsOf(_alternativePop, _alternative, _jazz).Select(song => song.Id)];
        _close = [.. SongsOf(_seed, _hardRock, _alternativeMetal).Select(song => song.Id)];
        _unknown = [.. SongsOf(_music).Select(song => song.Id)];

        // Every evening of the last weeks, the seed together with the far and the "Music" songs.
        for (int day = 1; day <= 14; day++)
        {
            DateTimeOffset evening = _now.AddDays(-day).AddHours(-2);
            int minute = 0;
            foreach (Song song in SongsOf(_seed, _alternativePop, _alternative, _music))
            {
                _repository.Play(song, evening.AddMinutes(minute -= 4));
            }
        }

        _repository.Playlists.Add([.. SongsOf(_seed, _alternativePop, _music).Select(song => song.Id)]);
    }

    [Test]
    public async Task ArtistRadio_FreshRadio_NeverPicksAFarGenreNorAMusicSong()
    {
        Dictionary<Guid, int> counts = await CountSongsAsync(Artist(), runs: 60, count: 10);

        counts.Keys.Should().NotIntersectWith(_far).And.NotIntersectWith(_unknown);
        counts.Keys.Should().BeSubsetOf(_close);
    }

    [Test]
    public async Task ArtistRadio_FreshRadio_PlaysMostlyTheArtistAndPrefersCloseGenres()
    {
        Dictionary<Guid, int> counts = await CountSongsAsync(Artist(), runs: 60, count: 10);

        double total = counts.Values.Sum();
        int own = SongsOf(_seed).Sum(song => counts.GetValueOrDefault(song.Id));
        int closeGenres = SongsOf(_hardRock, _alternativeMetal).Sum(song => counts.GetValueOrDefault(song.Id));
        (own / total).Should().BeGreaterThan(0.4);
        closeGenres.Should().BeGreaterThan(0);
    }

    [Test]
    public async Task ArtistRadio_CloseSongsLeft_NeverPicksAMusicSong()
    {
        // All but three close songs were played on this radio.
        Guid[] played = [.. _close.Take(_close.Count - 3)];

        for (int run = 0; run < 40; run++)
        {
            IReadOnlyList<RadioPick> picks = await CreateSelector(run).SelectAsync(Request(played, count: 3));

            picks.Select(pick => pick.TrackId).Should().BeSubsetOf(_close).And.NotIntersectWith(played);
        }
    }

    [Test]
    public async Task ArtistRadio_NoCloseSongsLeft_PicksMusicSongsOnlyAsASmallShareAndNeverAFarGenre()
    {
        Guid[] played = [.. _close];

        IReadOnlyList<RadioPick> picks = await CreateSelector(5).SelectAsync(Request(played, count: 10));

        picks.Should().HaveCount(10);
        picks.Select(pick => pick.TrackId).Should().NotIntersectWith(_far);
        RadioPick[] unknown = [.. picks.Where(pick => _unknown.Contains(pick.TrackId))];
        unknown.Should().HaveCount(1).And.OnlyContain(pick => pick.Reason == RadioReason.NoCloserSongs);
        picks.Where(pick => !_unknown.Contains(pick.TrackId))
            .Should().OnlyContain(pick => _close.Contains(pick.TrackId) && pick.Reason == RadioReason.PlayedEarlier);
    }

    [Test]
    public async Task ArtistRadio_LongRadio_KeepsMusicSongsBelowTheirShareAndNeverPlaysAFarGenre()
    {
        RadioSelector selector = CreateSelector(7);
        List<Guid> heard = [];

        // Like the clients, the request names each song of the radio once, where it played last.
        List<Guid> played = [];
        while (heard.Count < 200)
        {
            IReadOnlyList<RadioPick> picks = await selector.SelectAsync(Request(played, count: 10));
            picks.Should().NotBeEmpty();
            foreach (Guid id in picks.Select(pick => pick.TrackId))
            {
                heard.Add(id);
                played.Remove(id);
                played.Add(id);
            }
        }

        heard.Should().NotIntersectWith(_far);
        int unknown = heard.Count(_unknown.Contains);
        unknown.Should().BeGreaterThan(0);
        (unknown / (double)heard.Count).Should().BeLessThanOrEqualTo(RadioRules.UnknownGenreMaxShare);
    }

    [Test]
    public async Task ArtistRadio_SharedPlaylistsAndSessions_OnlyStrengthenCloseSongs()
    {
        Song[] closeInPlaylist = [.. SongsOf(_hardRock).Take(3)];
        _repository.Playlists.Add([SongsOf(_seed)[0].Id, .. closeInPlaylist.Select(song => song.Id)]);

        Dictionary<Guid, int> counts = await CountSongsAsync(Artist(), runs: 60, count: 10);

        double inPlaylist = closeInPlaylist.Average(song => counts.GetValueOrDefault(song.Id));
        double otherHardRock = SongsOf(_hardRock).Skip(3).Average(song => counts.GetValueOrDefault(song.Id));
        inPlaylist.Should().BeGreaterThan(otherHardRock * 1.5);
        counts.Keys.Should().NotIntersectWith(_far).And.NotIntersectWith(_unknown);
    }

    [Test]
    public async Task ArtistRadio_Discoveries_AreFewerThanInThePersonalRadioAndCloseOnly()
    {
        List<RadioPick> picks = [];
        for (int run = 0; run < 60; run++)
        {
            picks.AddRange(await CreateSelector(run).SelectAsync(Request([], count: 10)));
        }

        RadioPick[] discoveries = [.. picks.Where(pick => pick.Reason == RadioReason.Discovery)];
        discoveries.Should().NotBeEmpty();
        (discoveries.Length / (double)picks.Count).Should().BeLessThan(RadioRules.DiscoveryShare);
        discoveries.Select(pick => pick.TrackId).Should().BeSubsetOf(_close);
    }

    [Test]
    public async Task ArtistRadio_Reasons_NameTheArtistTheCloseGenreAndThePlaylist()
    {
        Song neighbor = SongsOf(_alternativeMetal)[0];
        _repository.Playlists.Add([.. SongsOf(_seed).Select(song => song.Id), neighbor.Id]);
        List<RadioPick> picks = [];
        for (int run = 0; run < 40; run++)
        {
            picks.AddRange(await CreateSelector(run).SelectAsync(Request([], count: 10)));
        }

        RadioPick[] chosen = [.. picks.Where(pick => pick.Reason != RadioReason.Discovery)];
        HashSet<Guid> own = [.. SongsOf(_seed).Select(song => song.Id)];
        chosen.Where(pick => own.Contains(pick.TrackId))
            .Should().OnlyContain(pick => pick.Reason == RadioReason.SameArtist);
        chosen.Where(pick => pick.TrackId == neighbor.Id)
            .Should().NotBeEmpty().And.OnlyContain(pick => pick.Reason == RadioReason.SamePlaylist);
        HashSet<Guid> hardRock = [.. SongsOf(_hardRock).Select(song => song.Id)];
        chosen.Where(pick => hardRock.Contains(pick.TrackId))
            .Should().NotBeEmpty().And.OnlyContain(pick => pick.Reason == RadioReason.CloseGenre);
    }

    [Test]
    public async Task ArtistRadio_SeedWithoutKnownGenre_PlaysEveryGenreLikeBefore()
    {
        Dictionary<Guid, int> counts = await CountSongsAsync(
            new RadioStation(RadioStationKind.Artist, _music),
            runs: 40,
            count: 10);

        // Nothing tells close from far: the songs heard together with it come, whatever their genre.
        counts.Keys.Should().IntersectWith(_far);
    }

    [Test]
    public async Task PersonalRadio_HistoryOfFarAndMusicSongs_KeepsItsBroadMix()
    {
        Dictionary<Guid, int> counts = [];
        for (int run = 0; run < 40; run++)
        {
            foreach (RadioPick pick in await CreateSelector(run).SelectAsync(
                new RadioRequest(_userId, RadioStation.Personal, [], [], [], 10, false)))
            {
                counts[pick.TrackId] = counts.GetValueOrDefault(pick.TrackId) + 1;
            }
        }

        // The personal radio follows what the profile listens to, close or far, also the "Music" songs.
        counts.Keys.Should().IntersectWith(_far);
        counts.Keys.Should().IntersectWith(_unknown);
        counts.Keys.Should().IntersectWith(SongsOf(_seed).Select(song => song.Id));
    }

    private RadioStation Artist()
    {
        return new RadioStation(RadioStationKind.Artist, _seed);
    }

    private RadioRequest Request(IReadOnlyList<Guid> played, int count)
    {
        return new RadioRequest(_userId, Artist(), played, [], [], count, false);
    }

    private async Task<Dictionary<Guid, int>> CountSongsAsync(RadioStation station, int runs, int count)
    {
        Dictionary<Guid, int> counts = [];
        for (int run = 0; run < runs; run++)
        {
            IReadOnlyList<RadioPick> picks = await CreateSelector(run)
                .SelectAsync(new RadioRequest(_userId, station, [], [], [], count, false));
            foreach (RadioPick pick in picks)
            {
                counts[pick.TrackId] = counts.GetValueOrDefault(pick.TrackId) + 1;
            }
        }

        return counts;
    }

    private RadioSelector CreateSelector(int seed)
    {
        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_now);
        return new RadioSelector(_repository, clock, new Random(seed));
    }

    private Song[] SongsOf(params Guid[] artists)
    {
        return [.. _repository.Songs.Where(song => song.Artists.Any(artists.Contains))];
    }
}
