using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.OnlineMetadata.Covers;
using WaveMP.Core.OnlineMetadata.Matches;
using WaveMP.Core.OnlineMetadata.Pictures;
using WaveMP.Core.OnlineMetadata.Searches;
using WaveMP.Core.OnlineMetadata.Tests.Fakes;
using WaveMP.Core.OnlineMetadata.Updates;
using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.OnlineMetadata.Tests.Pictures;

/// <summary>
/// The picture search of the review area: the releases found online and their front cover as the one picture of the
/// song or album. The search and the download are simulated; nothing reaches the internet.
/// </summary>
[TestFixture]
public class PictureSearchServiceTests
{
    private static readonly byte[] _picture = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static readonly Guid _track = Guid.NewGuid();
    private static readonly Guid _album = Guid.NewGuid();

    private IOnlineMetadataSearchService _search = null!;
    private IReleaseCoverDownloader _downloader = null!;
    private ILibraryCoverService _covers = null!;
    private FakeSnapshot<OnlineMetadataSettings> _settings = null!;
    private PictureSearchService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _search = Substitute.For<IOnlineMetadataSearchService>();
        _downloader = Substitute.For<IReleaseCoverDownloader>();
        _covers = Substitute.For<ILibraryCoverService>();
        _covers.UploadAsync(
                Arg.Any<LibraryCoverOwner>(),
                Arg.Any<ReadOnlyMemory<byte>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder));
        _settings = new FakeSnapshot<OnlineMetadataSettings>(new OnlineMetadataSettings { Enabled = true });
        _service = new PictureSearchService(_search, _downloader, _covers, _settings);
    }

    [Test]
    public void CandidatesOf_TrackMatches_NamesEachReleaseOnceTheBestFirst()
    {
        OnlineRelease first = Release("2004-09-27", "DE");
        OnlineRelease second = Release("2005", "GB");
        TrackMatch[] matches =
        [
            Track(first, 80, "Reise, Reise"),
            Track(second, 95, "Reise, Reise (Tour)"),
            Track(first, 90, "Reise, Reise"),
            Track(null, 100, "Single"),
        ];

        IReadOnlyList<PictureCandidate> candidates = PictureSearchService.CandidatesOf(matches);

        candidates.Should().Equal(
            new PictureCandidate(second.Id, "Reise, Reise (Tour)", "Band", "2005", "GB", "CD", 95),
            new PictureCandidate(first.Id, "Reise, Reise", "Band", "2004-09-27", "DE", "CD", 90));
    }

    [Test]
    public void CandidatesOf_ManyReleases_KeepsTheFirstAndTheOrderOfEqualAgreements()
    {
        AlbumMatch[] matches =
        [
            .. Enumerable.Range(0, PictureSearchService.MaxCandidates + 5)
                .Select(index => new AlbumMatch(
                    Release($"{2000 + index}", null),
                    50,
                    new OnlineAlbumValues($"Album {index}", null, null, null))),
        ];

        IReadOnlyList<PictureCandidate> candidates = PictureSearchService.CandidatesOf(matches);

        candidates.Should().HaveCount(PictureSearchService.MaxCandidates);
        candidates.Select(candidate => candidate.ReleaseId)
            .Should().Equal(matches.Take(PictureSearchService.MaxCandidates).Select(match => match.Release.Id));
    }

    [Test]
    public async Task SearchTrackAsync_Found_ReturnsTheReleases()
    {
        OnlineRelease release = Release("2004", "DE");
        _search.SearchTrackAsync(_track, Arg.Any<CancellationToken>())
            .Returns(new TrackSearchResult(OnlineSearchStatus.Searched, null, [Track(release, 90, "Reise, Reise")]));

        PictureSearchResult result = await _service.SearchTrackAsync(_track);

        result.Status.Should().Be(OnlineSearchStatus.Searched);
        result.Candidates.Select(candidate => candidate.ReleaseId).Should().Equal(release.Id);
    }

    [Test]
    public async Task SearchAlbumAsync_RateLimited_PassesTheWaitOn()
    {
        _search.SearchAlbumAsync(_album, Arg.Any<CancellationToken>())
            .Returns(AlbumSearchResult.Failure(OnlineSearchStatus.RateLimited, TimeSpan.FromSeconds(30)));

        PictureSearchResult result = await _service.SearchAlbumAsync(_album);

        result.Should().BeEquivalentTo(new
        {
            Status = OnlineSearchStatus.RateLimited,
            Candidates = Array.Empty<PictureCandidate>(),
            RetryAfter = (TimeSpan?)TimeSpan.FromSeconds(30),
        });
    }

    [Test]
    public async Task ApplyAsync_FrontCover_IsWrittenAsTheOnePictureOfTheSong()
    {
        var releaseId = Guid.NewGuid();
        _downloader.DownloadAsync(releaseId, Arg.Any<CancellationToken>())
            .Returns(new ReleaseCoverDownload(_picture, null));

        PictureApplyResult result = await _service.ApplyAsync(LibraryCoverOwner.Track(_track), releaseId);

        result.Should().Be(new PictureApplyResult(
            null,
            LibraryCoverSaveResult.SavedIn(LibraryImageStorage.MediaFolder)));
        await _covers.Received(1).UploadAsync(
            LibraryCoverOwner.Track(_track),
            Arg.Is<ReadOnlyMemory<byte>>(picture => picture.ToArray().SequenceEqual(_picture)),
            releaseId,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ApplyAsync_NoFrontCover_WritesNothing()
    {
        var releaseId = Guid.NewGuid();
        _downloader.DownloadAsync(releaseId, Arg.Any<CancellationToken>())
            .Returns(new ReleaseCoverDownload(null, OnlineApplyError.RateLimited, TimeSpan.FromSeconds(5)));

        PictureApplyResult result = await _service.ApplyAsync(LibraryCoverOwner.Album(_album), releaseId);

        result.Should().Be(new PictureApplyResult(OnlineApplyError.RateLimited, null, TimeSpan.FromSeconds(5)));
        _covers.ReceivedCalls().Should().BeEmpty();
    }

    [Test]
    public async Task ApplyAsync_OnlineServicesOff_DownloadsNothing()
    {
        _settings.Current = new OnlineMetadataSettings { Enabled = false };

        PictureApplyResult result = await _service.ApplyAsync(LibraryCoverOwner.Album(_album), Guid.NewGuid());

        result.Error.Should().Be(OnlineApplyError.Disabled);
        _downloader.ReceivedCalls().Should().BeEmpty();
        _covers.ReceivedCalls().Should().BeEmpty();
    }

    private static OnlineRelease Release(string date, string? country)
    {
        return new OnlineRelease(Guid.NewGuid(), date, country, "CD", 11);
    }

    private static TrackMatch Track(OnlineRelease? release, int agreement, string album)
    {
        return new TrackMatch(
            Guid.NewGuid(),
            release,
            agreement,
            TimeSpan.FromMinutes(4),
            new OnlineTrackValues("Song", "Band", album, null, 2004, 1, 1, null));
    }
}
