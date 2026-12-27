using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Radio.Selections;
using WaveMP.Core.Radio.Stations;
using Song = WaveMP.Core.Radio.Tests.Selections.FakeRadioRepository.Song;

namespace WaveMP.Core.Radio.Tests.Selections;

/// <summary>
/// The ranking rules of the radio with a synthetic library and history: five artists of ten songs each. The profile
/// listens a lot to Alpha (rock of the nineties), sometimes to Beta (rock of the nineties, heard in the same
/// sessions), never to Echo (rock of the nineties as well), once long ago to Delta (pop of the 2010s) and never to
/// Charlie (jazz of the sixties).
/// </summary>
[TestFixture]
public class RadioSelectorTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _alpha = Guid.NewGuid();
    private readonly Guid _beta = Guid.NewGuid();
    private readonly Guid _charlie = Guid.NewGuid();
    private readonly Guid _delta = Guid.NewGuid();
    private readonly Guid _echo = Guid.NewGuid();
    private Guid _rock;
    private Guid _jazz;
    private Guid _pop;
    private readonly Guid _calm = Guid.NewGuid();
    private readonly Guid _alphaAlbum = Guid.NewGuid();
    private FakeRadioRepository _repository = null!;
    private Dictionary<Guid, Guid> _artistOf = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeRadioRepository();
        _rock = _repository.Genre("rock");
        _jazz = _repository.Genre("jazz");
        _pop = _repository.Genre("pop");
        for (int index = 0; index < 10; index++)
        {
            _repository.Add(_alpha, _rock, year: 1994, album: index < 5 ? _alphaAlbum : null);
            _repository.Add(_beta, _rock, year: 1996);
            _repository.Add(_charlie, _jazz, mood: index < 5 ? _calm : null, year: 1963);
            _repository.Add(_delta, _pop, year: 2015);
            _repository.Add(_echo, _rock, year: 1998);
        }

        _artistOf = _repository.Songs.ToDictionary(song => song.Id, song => song.Artists[0]);

        // Evening sessions of the last weeks: Alpha a lot, Beta in between.
        for (int day = 1; day <= 14; day++)
        {
            DateTimeOffset evening = _now.AddDays(-day).AddHours(-2);
            foreach (Song song in SongsOf(_alpha).Take(6))
            {
                _repository.Play(song, evening.AddMinutes(-Random(song) * 30));
            }

            _repository.Play(SongsOf(_beta)[day % 10], evening.AddMinutes(-20));
        }

        _repository.Play(SongsOf(_delta)[0], _now.AddDays(-400));
    }

    [Test]
    public async Task PersonalRadio_SyntheticHistory_PlaysMostlyMusicLikeTheMusicOfTheProfile()
    {
        Dictionary<Guid, int> artists = await CountArtistsAsync(RadioStation.Personal, runs: 40, count: 10);

        int rock = artists[_alpha] + artists[_beta] + artists[_echo];
        double total = artists.Values.Sum();
        (rock / total).Should().BeGreaterThan(0.85);
        artists[_alpha].Should().BeGreaterThan(artists[_echo]);
        artists[_charlie].Should().BeLessThan(artists[_echo]);
    }

    [Test]
    public async Task PersonalRadio_SimilarSongsNeverPlayed_KeepAShare()
    {
        Dictionary<Guid, int> artists = await CountArtistsAsync(RadioStation.Personal, runs: 40, count: 10);

        // Echo was never played but sounds like Alpha: the less known similar songs keep the radio fresh.
        (artists[_echo] / (double)artists.Values.Sum()).Should().BeGreaterThan(0.08);
    }

    [Test]
    public async Task PersonalRadio_OftenSkippedSongs_ComeLessOften()
    {
        Song[] alpha = [.. SongsOf(_alpha).Take(6)];
        foreach (Song song in alpha.Take(3))
        {
            _repository.Skips[song.Id] = 60;
        }

        Dictionary<Guid, int> counts = await CountSongsAsync(RadioStation.Personal, runs: 60, count: 5);

        int skipped = alpha.Take(3).Sum(song => counts.GetValueOrDefault(song.Id));
        int kept = alpha.Skip(3).Sum(song => counts.GetValueOrDefault(song.Id));
        skipped.Should().BeLessThan(kept / 2);
    }

    [Test]
    public async Task PersonalRadio_SongsWithThumbsDown_NeverCome()
    {
        foreach (Song song in SongsOf(_alpha))
        {
            song.IsDisliked = true;
        }

        Dictionary<Guid, int> artists = await CountArtistsAsync(RadioStation.Personal, runs: 20, count: 10);

        artists[_alpha].Should().Be(0);
    }

    [Test]
    public async Task PersonalRadio_SongsOfTheRadioSoFar_DoNotComeAgain()
    {
        Guid[] played = [.. _repository.Songs.Take(30).Select(song => song.Id)];

        IReadOnlyList<Guid> picked = await CreateSelector(1)
            .SelectAsync(Request(RadioStation.Personal, 20, played))
            .IdsAsync();

        picked.Should().HaveCount(20).And.NotIntersectWith(played);
    }

    [Test]
    public async Task PersonalRadio_EverySongPlayed_GoesOnWithTheOlderHalf()
    {
        Guid[] played = [.. _repository.Songs.Select(song => song.Id)];

        IReadOnlyList<Guid> picked = await CreateSelector(2)
            .SelectAsync(Request(RadioStation.Personal, 10, played))
            .IdsAsync();

        picked.Should().HaveCount(10).And.BeSubsetOf(played.Take(played.Length / 2));
    }

    [Test]
    public async Task PersonalRadio_SkipsDuringTheRadio_MakeTheArtistComeLessOften()
    {
        Guid[] skipped = [.. SongsOf(_alpha).Take(3).Select(song => song.Id)];
        Dictionary<Guid, int> before = await CountArtistsAsync(RadioStation.Personal, runs: 40, count: 5);

        Dictionary<Guid, int> after = await CountArtistsAsync(
            RadioStation.Personal,
            runs: 40,
            count: 5,
            played: skipped,
            skippedIds: skipped);

        after[_alpha].Should().BeLessThan(before[_alpha] / 2);
    }

    [Test]
    public async Task PersonalRadio_FavoriteDuringTheRadio_MakesItsArtistComeMoreOften()
    {
        Song favorite = SongsOf(_charlie)[0];
        favorite.IsFavorite = true;
        Dictionary<Guid, int> before = await CountArtistsAsync(RadioStation.Personal, runs: 40, count: 5);

        Dictionary<Guid, int> after = await CountArtistsAsync(
            RadioStation.Personal,
            runs: 40,
            count: 5,
            played: [favorite.Id]);

        after[_charlie].Should().BeGreaterThan(before[_charlie] + 10);
    }

    [Test]
    public async Task GenreRadio_Always_PlaysOnlyTheGenre()
    {
        Dictionary<Guid, int> artists = await CountArtistsAsync(
            new RadioStation(RadioStationKind.Genre, _jazz),
            runs: 10,
            count: 10);

        artists.Where(entry => entry.Key != _charlie).Should().OnlyContain(entry => entry.Value == 0);
        artists[_charlie].Should().Be(100);
    }

    [Test]
    public async Task GenreRadio_Reasons_AreTheGenreOrADiscovery()
    {
        IReadOnlyList<RadioPick> picks = await CreateSelector(8)
            .SelectAsync(Request(new RadioStation(RadioStationKind.Genre, _rock), 30));

        picks.Should().NotBeEmpty()
            .And.OnlyContain(pick => pick.Reason == RadioReason.SameGenre || pick.Reason == RadioReason.Discovery);
    }

    [Test]
    public async Task PersonalRadio_Reasons_NameTheSongsTheProfilePlaysMost()
    {
        HashSet<Guid> often = [.. SongsOf(_alpha).Take(6).Select(song => song.Id)];
        List<RadioPick> picks = [];
        for (int run = 0; run < 20; run++)
        {
            picks.AddRange(await CreateSelector(run).SelectAsync(Request(RadioStation.Personal, 10)));
        }

        picks.Where(pick => often.Contains(pick.TrackId) && pick.Reason != RadioReason.Discovery)
            .Should().NotBeEmpty()
            .And.OnlyContain(pick => pick.Reason == RadioReason.OftenPlayed
                || pick.Reason == RadioReason.OftenHeardTogether);
        picks.Where(pick => !often.Contains(pick.TrackId))
            .Should().OnlyContain(pick => pick.Reason != RadioReason.SameArtist
                && pick.Reason != RadioReason.NoCloserSongs);
    }

    [Test]
    public async Task MoodRadio_Always_PlaysOnlyTheMood()
    {
        HashSet<Guid> calm = [.. _repository.Songs.Where(song => song.Mood == _calm).Select(song => song.Id)];

        IReadOnlyList<Guid> picked = await CreateSelector(3)
            .SelectAsync(Request(new RadioStation(RadioStationKind.Mood, _calm), 20)).IdsAsync();

        picked.Should().HaveCount(5).And.OnlyContain(id => calm.Contains(id));
    }

    [Test]
    public async Task ArtistRadio_Artist_PlaysTheArtistAndRelatedArtistsMostly()
    {
        Dictionary<Guid, int> artists = await CountArtistsAsync(
            new RadioStation(RadioStationKind.Artist, _beta),
            runs: 40,
            count: 10);

        double total = artists.Values.Sum();
        (artists[_beta] / total).Should().BeGreaterThan(0.3);

        // Alpha is heard in the same sessions as Beta and shares its genre; Delta and Charlie share nothing.
        artists[_alpha].Should().BeGreaterThan(artists[_delta] + artists[_charlie]);
    }

    [Test]
    public async Task AlbumRadio_Album_NeverPlaysTheAlbumItself()
    {
        HashSet<Guid> album = [.. _repository.Songs.Where(song => song.Album == _alphaAlbum).Select(song => song.Id)];

        Dictionary<Guid, int> counts = await CountSongsAsync(
            new RadioStation(RadioStationKind.Album, _alphaAlbum),
            runs: 20,
            count: 10);

        counts.Keys.Should().NotIntersectWith(album);
    }

    [Test]
    public async Task SongRadio_SongInAPlaylist_PrefersTheSongsOfThePlaylist()
    {
        Song seed = SongsOf(_echo)[0];
        Song[] playlist = [.. SongsOf(_beta).Take(3)];
        _repository.Playlists.Add([seed.Id, .. playlist.Select(song => song.Id)]);

        Dictionary<Guid, int> counts = await CountSongsAsync(
            new RadioStation(RadioStationKind.Track, seed.Id),
            runs: 40,
            count: 5);

        double inPlaylist = playlist.Average(song => counts.GetValueOrDefault(song.Id));
        double otherBeta = SongsOf(_beta).Skip(3).Average(song => counts.GetValueOrDefault(song.Id));
        // The songs of the playlist come more often than the other songs of their artist, which is related only.
        inPlaylist.Should().BeGreaterThan(otherBeta * 1.5);
        counts.Should().NotContainKey(seed.Id);
    }

    [Test]
    public async Task SongRadio_SongInAPlaylistWithSongsOfAFarGenre_NeverPlaysThem()
    {
        Song seed = SongsOf(_charlie)[0];
        Song[] playlist = [.. SongsOf(_delta).Take(3)];
        _repository.Playlists.Add([seed.Id, .. playlist.Select(song => song.Id)]);

        Dictionary<Guid, int> artists = await CountArtistsAsync(
            new RadioStation(RadioStationKind.Track, seed.Id),
            runs: 40,
            count: 5);

        // Pop is far from jazz: the shared playlist alone does not bring it in.
        artists[_delta].Should().Be(0);
        artists.Where(entry => entry.Key != _charlie).Should().OnlyContain(entry => entry.Value == 0);
    }

    [Test]
    public async Task Radio_SongsWithVideoOnly_FollowTheSettingOfTheProfile()
    {
        Song clip = _repository.Add(_charlie, _jazz, year: 1963, hasAudio: false);
        RadioStation jazz = new(RadioStationKind.Genre, _jazz);

        IReadOnlyList<Guid> without = await CreateSelector(4).SelectAsync(Request(jazz, 50)).IdsAsync();
        IReadOnlyList<Guid> with = await CreateSelector(4)
            .SelectAsync(Request(jazz, 50) with { IncludeVideoOnly = true }).IdsAsync();

        without.Should().NotContain(clip.Id);
        with.Should().Contain(clip.Id);
    }

    private async Task<Dictionary<Guid, int>> CountArtistsAsync(
        RadioStation station,
        int runs,
        int count,
        IReadOnlyList<Guid>? played = null,
        IReadOnlyList<Guid>? skippedIds = null)
    {
        Dictionary<Guid, int> counts = new() { [_alpha] = 0, [_beta] = 0, [_charlie] = 0, [_delta] = 0, [_echo] = 0 };
        foreach ((Guid song, int times) in await CountSongsAsync(station, runs, count, played, skippedIds))
        {
            counts[_artistOf[song]] += times;
        }

        return counts;
    }

    private async Task<Dictionary<Guid, int>> CountSongsAsync(
        RadioStation station,
        int runs,
        int count,
        IReadOnlyList<Guid>? played = null,
        IReadOnlyList<Guid>? skippedIds = null)
    {
        Dictionary<Guid, int> counts = [];
        RadioSelector selector = CreateSelector(17);
        for (int run = 0; run < runs; run++)
        {
            IReadOnlyList<Guid> picked = await selector
                .SelectAsync(Request(station, count, played, skippedIds))
                .IdsAsync();
            foreach (Guid song in picked)
            {
                counts[song] = counts.GetValueOrDefault(song) + 1;
            }
        }

        return counts;
    }

    private RadioRequest Request(
        RadioStation station,
        int count,
        IReadOnlyList<Guid>? played = null,
        IReadOnlyList<Guid>? skipped = null)
    {
        return new RadioRequest(_userId, station, played ?? [], skipped ?? [], [], count, false);
    }

    private RadioSelector CreateSelector(int seed)
    {
        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_now);
        return new RadioSelector(_repository, clock, new Random(seed));
    }

    private Song[] SongsOf(Guid artist)
    {
        return [.. _repository.Songs.Where(song => song.Artists.Contains(artist))];
    }

    private static int Random(Song song)
    {
        return Math.Abs(song.Id.GetHashCode() % 3);
    }
}
