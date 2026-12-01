using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Collection.Dislikes;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Collection.Tests.Dislikes;

[TestFixture]
public class DislikeServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 10, 30, 0, 123, TimeSpan.Zero);

    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _trackId = Guid.NewGuid();
    private ITrackDislikeRepository _dislikes = null!;
    private DislikeService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _dislikes = Substitute.For<ITrackDislikeRepository>();
        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_now.AddTicks(7));
        _service = new DislikeService(_dislikes, clock);
    }

    [Test]
    public async Task AddAsync_ExistingTrack_GivesTheThumbsDownAtTheTimeInMicroseconds()
    {
        _dislikes.AddAsync(_userId, _trackId, _now, Arg.Any<CancellationToken>()).Returns(true);

        DislikeStatus status = await _service.AddAsync(_userId, _trackId);

        status.Should().Be(DislikeStatus.Done);
        await _dislikes.Received(1).AddAsync(_userId, _trackId, _now, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AddAsync_UnknownTrack_ReturnsNotFound()
    {
        _dislikes.AddAsync(_userId, _trackId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(false);

        (await _service.AddAsync(_userId, _trackId)).Should().Be(DislikeStatus.NotFound);
    }

    [TestCase(true, DislikeStatus.Done)]
    [TestCase(false, DislikeStatus.NotFound)]
    public async Task RemoveAsync_Track_TakesBackTheThumbsDown(bool found, DislikeStatus expected)
    {
        _dislikes.RemoveAsync(_userId, _trackId, Arg.Any<CancellationToken>()).Returns(found);

        (await _service.RemoveAsync(_userId, _trackId)).Should().Be(expected);
        await _dislikes.DidNotReceiveWithAnyArgs().AddAsync(default, default, default);
    }
}
