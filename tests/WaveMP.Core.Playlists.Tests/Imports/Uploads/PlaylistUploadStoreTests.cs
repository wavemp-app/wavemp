using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Playlists.Imports.Uploads;
using WaveMP.Core.Playlists.Options;

namespace WaveMP.Core.Playlists.Tests.Imports.Uploads;

[TestFixture]
public class PlaylistUploadStoreTests
{
    private readonly Guid _userId = Guid.CreateVersion7();
    private DateTimeOffset _now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    private PlaylistOptions _options = null!;
    private PlaylistUploadStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _options = new PlaylistOptions
        {
            ImportUploadLifetime = TimeSpan.FromMinutes(10),
            MaxImportUploadsPerUser = 2,
            MaxImportUploadBytes = 10,
        };
        TimeProvider timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(_ => _now);
        _store = new PlaylistUploadStore(timeProvider, Microsoft.Extensions.Options.Options.Create(_options));
    }

    [Test]
    public void Find_UploadOfTheProfile_IsKeptForAnotherLifetime()
    {
        PlaylistUpload upload = _store.Add(_userId, [1, 2], "a.csv");
        _now += TimeSpan.FromMinutes(9);

        PlaylistUpload? found = _store.Find(_userId, upload.Id);
        _now += TimeSpan.FromMinutes(9);

        found!.ExpiresAt.Should().Be(_now - TimeSpan.FromMinutes(9) + TimeSpan.FromMinutes(10));
        _store.Find(_userId, upload.Id).Should().NotBeNull();
        _now += TimeSpan.FromMinutes(10);
        _store.Find(_userId, upload.Id).Should().BeNull();
    }

    [Test]
    public void Find_UploadOfAnotherProfile_IsNotFound()
    {
        PlaylistUpload upload = _store.Add(_userId, [1], null);

        _store.Find(Guid.CreateVersion7(), upload.Id).Should().BeNull();
        _store.Remove(Guid.CreateVersion7(), upload.Id).Should().BeFalse();
        _store.Remove(_userId, upload.Id).Should().BeTrue();
        _store.Find(_userId, upload.Id).Should().BeNull();
    }

    [Test]
    public void Add_MoreUploadsOrBytesThanAllowed_RemovesTheOldest()
    {
        PlaylistUpload first = _store.Add(_userId, [1], null);
        PlaylistUpload second = _store.Add(_userId, [2], null);
        PlaylistUpload third = _store.Add(_userId, [3], null);

        _store.Find(_userId, first.Id).Should().BeNull();
        _store.Find(_userId, second.Id).Should().NotBeNull();

        var other = Guid.CreateVersion7();
        PlaylistUpload large = _store.Add(other, new byte[10], null);

        _store.Find(_userId, second.Id).Should().BeNull();
        _store.Find(_userId, third.Id).Should().BeNull();
        _store.Find(other, large.Id).Should().NotBeNull();
    }
}
