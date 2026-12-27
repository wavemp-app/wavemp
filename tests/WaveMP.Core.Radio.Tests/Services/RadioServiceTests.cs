using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Radio.Selections;
using WaveMP.Core.Radio.Services;
using WaveMP.Core.Radio.Stations;
using WaveMP.Core.Users.Settings;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Radio.Tests.Services;

[TestFixture]
public class RadioServiceTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private IUserSettingsService _settings = null!;
    private IRadioSelector _selector = null!;
    private IRadioRepository _radio = null!;
    private ITrackRepository _tracks = null!;
    private RadioService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _settings = Substitute.For<IUserSettingsService>();
        _selector = Substitute.For<IRadioSelector>();
        _selector.SelectAsync(default!, default).ReturnsForAnyArgs([]);
        _radio = Substitute.For<IRadioRepository>();
        _tracks = Substitute.For<ITrackRepository>();
        _service = new RadioService(_settings, _selector, _radio, _tracks);
    }

    [Test]
    public async Task SelectAsync_UnknownUser_FailsWithoutChoosing()
    {
        _settings.GetAsync(_userId, Arg.Any<CancellationToken>()).Returns((UserSettings?)null);

        RadioResult result = await _service.SelectAsync(_userId, Command(RadioStation.Personal));

        result.Status.Should().Be(RadioStatus.UserNotFound);
        await _selector.DidNotReceiveWithAnyArgs().SelectAsync(default!, default);
    }

    [Test]
    public async Task SelectAsync_UnknownSeed_FailsWithoutChoosing()
    {
        GivenSettings(new UserSettings { UserId = _userId });
        var genre = Guid.NewGuid();
        _radio.ExistsAsync(RadioSeedType.Genre, genre, Arg.Any<CancellationToken>()).Returns(false);

        RadioResult result = await _service.SelectAsync(
            _userId,
            Command(new RadioStation(RadioStationKind.Genre, genre)));

        result.Status.Should().Be(RadioStatus.SeedNotFound);
        await _selector.DidNotReceiveWithAnyArgs().SelectAsync(default!, default);
    }

    [Test]
    public async Task SelectAsync_SeedRadioWithoutSeed_FailsWithoutChoosing()
    {
        GivenSettings(new UserSettings { UserId = _userId });

        RadioResult result = await _service.SelectAsync(_userId, Command(new RadioStation(RadioStationKind.Artist)));

        result.Status.Should().Be(RadioStatus.SeedNotFound);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task SelectAsync_Always_PassesTheRequestWithTheVideoOnlySettingOfTheUser(bool includeVideoOnly)
    {
        GivenSettings(new UserSettings { UserId = _userId, AutoplayIncludeVideoOnly = includeVideoOnly });
        var artist = Guid.NewGuid();
        var played = Guid.NewGuid();
        var skipped = Guid.NewGuid();
        var excluded = Guid.NewGuid();
        _radio.ExistsAsync(RadioSeedType.Artist, artist, Arg.Any<CancellationToken>()).Returns(true);
        RadioStation station = new(RadioStationKind.Artist, artist);

        await _service.SelectAsync(_userId, new RadioCommand(station, [played], [skipped], [excluded], 7));

        await _selector.Received(1).SelectAsync(
            Arg.Is<RadioRequest>(request =>
                request.UserId == _userId
                && request.Station == station
                && request.IncludeVideoOnly == includeVideoOnly
                && request.Count == 7
                && request.PlayedTrackIds.SequenceEqual(new[] { played })
                && request.SkippedTrackIds.SequenceEqual(new[] { skipped })
                && request.ExcludedTrackIds.SequenceEqual(new[] { excluded })),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SelectAsync_LongRadio_PassesItsLastSongs()
    {
        GivenSettings(new UserSettings { UserId = _userId });
        Guid[] played = [.. Enumerable.Range(0, RadioLimits.MaxPlayedTracks + 20).Select(_ => Guid.NewGuid())];

        await _service.SelectAsync(_userId, new RadioCommand(RadioStation.Personal, played, [], [], 5));

        await _selector.Received(1).SelectAsync(
            Arg.Is<RadioRequest>(request => request.PlayedTrackIds.SequenceEqual(played.Skip(20))),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SelectAsync_ChosenSongs_ReturnsThemInTheOrderOfTheChoiceWithTheirReasonsWithoutRemovedTracks()
    {
        GivenSettings(new UserSettings { UserId = _userId });
        TrackRow first = Row("First");
        TrackRow second = Row("Second");
        _selector.SelectAsync(default!, default).ReturnsForAnyArgs(
        [
            new RadioPick(second.Id, RadioReason.Discovery),
            new RadioPick(Guid.NewGuid(), RadioReason.SameArtist),
            new RadioPick(first.Id, RadioReason.CloseGenre),
        ]);
        _tracks.ListByIdsAsync(default!, default, default).ReturnsForAnyArgs([first, second]);

        RadioResult result = await _service.SelectAsync(_userId, Command(RadioStation.Personal));

        result.Status.Should().Be(RadioStatus.Ok);
        result.Tracks.Should().Equal(
            new RadioTrack(second, RadioReason.Discovery),
            new RadioTrack(first, RadioReason.CloseGenre));
    }

    [Test]
    public async Task SelectAsync_NothingChosen_ReturnsNoSongs()
    {
        GivenSettings(new UserSettings { UserId = _userId });

        RadioResult result = await _service.SelectAsync(_userId, Command(RadioStation.Personal));

        result.Status.Should().Be(RadioStatus.Ok);
        result.Tracks.Should().BeEmpty();
        await _tracks.DidNotReceiveWithAnyArgs().ListByIdsAsync(default!, default, default);
    }

    [TestCase(0)]
    [TestCase(RadioLimits.MaxCount + 1)]
    public async Task SelectAsync_CountOutOfRange_Throws(int count)
    {
        Func<Task> select = () => _service.SelectAsync(_userId, Command(RadioStation.Personal, count));

        await select.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task ListStationsAsync_Always_AsksForTheLimitsOfTheHomePage()
    {
        RadioStationsRow stations = new([], [], []);
        _radio.ListStationsAsync(_userId, RadioStationLimits.RecentPlays, RadioStationLimits.MaxPerKind, default)
            .Returns(stations);

        RadioStationsRow result = await _service.ListStationsAsync(_userId);

        result.Should().BeSameAs(stations);
    }

    private void GivenSettings(UserSettings settings)
    {
        _settings.GetAsync(_userId, Arg.Any<CancellationToken>()).Returns(settings);
    }

    private static RadioCommand Command(RadioStation station, int count = RadioLimits.DefaultCount)
    {
        return new RadioCommand(station, [], [], [], count);
    }

    private static TrackRow Row(string title)
    {
        return new TrackRow(
            Guid.NewGuid(),
            title,
            null,
            null,
            null,
            null,
            null,
            null,
            false,
            null,
            null,
            null,
            null,
            null,
            true,
            false,
            false,
            DateTimeOffset.UnixEpoch);
    }
}
