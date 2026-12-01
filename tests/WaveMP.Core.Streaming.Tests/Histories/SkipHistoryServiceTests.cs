using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Streaming.Histories;
using WaveMP.Core.Streaming.Options;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Streaming.Tests.Histories;

[TestFixture]
public class SkipHistoryServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);

    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _trackId = Guid.NewGuid();
    private ITrackSkipRepository _skips = null!;
    private SkipHistoryService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _skips = Substitute.For<ITrackSkipRepository>();
        _skips.AddAsync(Arg.Any<TrackSkip>(), Arg.Any<CancellationToken>()).Returns(true);
        TimeProvider timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(_now);
        _service = new SkipHistoryService(
            _skips,
            timeProvider,
            Microsoft.Extensions.Options.Options.Create(new StreamingOptions()));
    }

    [Test]
    public async Task RecordAsync_WithTime_SavesTheSkipOfTheUser()
    {
        DateTimeOffset skippedAt = _now.AddMinutes(-2);

        SkipStatus status = await _service.RecordAsync(_userId, _trackId, skippedAt);

        status.Should().Be(SkipStatus.Created);
        await _skips.Received(1).AddAsync(
            Arg.Is<TrackSkip>(skip => skip.UserId == _userId
                && skip.TrackId == _trackId
                && skip.SkippedAt == skippedAt
                && skip.Id != Guid.Empty),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RecordAsync_WithoutTime_SavesTheSkipNow()
    {
        await _service.RecordAsync(_userId, _trackId, null);

        await _skips.Received(1).AddAsync(
            Arg.Is<TrackSkip>(skip => skip.SkippedAt == _now),
            Arg.Any<CancellationToken>());
    }

    [TestCase(5)]
    [TestCase(-60 * 24 * 8)]
    public async Task RecordAsync_TimeInTheFutureOrTooOld_SavesNothing(int minutes)
    {
        SkipStatus status = await _service.RecordAsync(_userId, _trackId, _now.AddMinutes(minutes));

        status.Should().Be(SkipStatus.InvalidSkippedAt);
        await _skips.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Test]
    public async Task RecordAsync_UnknownSong_ReportsIt()
    {
        _skips.AddAsync(Arg.Any<TrackSkip>(), Arg.Any<CancellationToken>()).Returns(false);

        SkipStatus status = await _service.RecordAsync(_userId, _trackId, null);

        status.Should().Be(SkipStatus.TrackNotFound);
    }
}
