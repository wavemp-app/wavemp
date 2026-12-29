using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Genres;
using WaveMP.Core.OnlineMetadata.Options;
using WaveMP.Core.OnlineMetadata.Tests.Fakes;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Core.Settings.Groups;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.OnlineMetadata.Tests.Genres;

/// <summary>
/// The order of the lookup of a missing genre, with every service simulated: identification by the MusicBrainz id,
/// a certain search or the fingerprint; then the genres of the recording, the release group and the artist; then the
/// tags of Last.fm, filtered to the genres of MusicBrainz; then Discogs with a token; otherwise no genre.
/// </summary>
[TestFixture]
public class GenreFinderTests
{
    private static readonly Guid _recording = Guid.Parse("b1a9c0e9-d987-4042-ae91-78d6a3267d69");
    private static readonly Guid _fingerprinted = Guid.Parse("c2a9c0e9-d987-4042-ae91-78d6a3267d69");
    private static readonly Guid _releaseGroup = Guid.Parse("1b022e01-4da6-387b-8658-8678046e4cef");
    private static readonly Guid _artist = Guid.Parse("5b11f4ce-a62d-471e-81fc-a69a8278c7da");

    private IMusicBrainzGenreClient _musicBrainz = null!;
    private IAcoustIdClient _acoustId = null!;
    private ILastFmTagClient _lastFm = null!;
    private IDiscogsClient _discogs = null!;
    private IAudioFingerprinter _fingerprinter = null!;
    private IMediaFileLocator _locator = null!;
    private IServiceKeyProvider _keys = null!;
    private IGenreLookupRepository _repository = null!;
    private string _audioFile = null!;
    private GenreFinder _finder = null!;

    [SetUp]
    public void SetUp()
    {
        _musicBrainz = Substitute.For<IMusicBrainzGenreClient>();
        _acoustId = Substitute.For<IAcoustIdClient>();
        _lastFm = Substitute.For<ILastFmTagClient>();
        _discogs = Substitute.For<IDiscogsClient>();
        _fingerprinter = Substitute.For<IAudioFingerprinter>();
        _locator = Substitute.For<IMediaFileLocator>();
        _keys = Substitute.For<IServiceKeyProvider>();
        _repository = Substitute.For<IGenreLookupRepository>();
        _audioFile = Path.GetTempFileName();
        _locator.TryGetFullPath(Arg.Any<Guid>(), Arg.Any<string>(), out Arg.Any<string>())
            .Returns(call =>
            {
                call[2] = _audioFile;
                return true;
            });

        // Nothing is known unless a test says so: no key, nothing kept, no genre in the library.
        _keys.GetAsync(Arg.Any<ExternalService>(), Arg.Any<CancellationToken>()).Returns((ServiceKeyValues?)null);
        _repository.FindCachedAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<string>?)null);
        _repository.FindGenreNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((string?)null);
        _musicBrainz.SearchRecordingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<MusicBrainzRecording>>([]));
        _musicBrainz.GetRecordingAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Found(Recording(call.Arg<Guid>())));
        _musicBrainz.GetReleaseGroupGenresAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<OnlineGenre>>([]));
        _musicBrainz.GetArtistGenresAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<OnlineGenre>>([]));
        _musicBrainz.GetGenreNamesAsync(Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<string>>(["grunge", "alternative rock", "hip hop", "rock"]));
        _lastFm.GetTrackTagsAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<OnlineGenre>>([]));
        _lastFm.GetArtistTagsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<OnlineGenre>>([]));
        _discogs.SearchReleasesAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<DiscogsRelease>>([]));

        _finder = new GenreFinder(
            _musicBrainz,
            _acoustId,
            _lastFm,
            _discogs,
            _fingerprinter,
            _locator,
            _keys,
            _repository,
            new FakeSnapshot<LibrarySettings>(new LibrarySettings()),
            Microsoft.Extensions.Options.Options.Create(new GenreLookupOptions()),
            new SimulatedClock(),
            NullLogger<GenreFinder>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        File.Delete(_audioFile);
    }

    [Test]
    public async Task FindAsync_MusicBrainzIdInTheTags_UsesTheRecordingWithoutSearching()
    {
        GivenRecordingGenres(_recording, "grunge");

        GenreFinding finding = await _finder.FindAsync(Track(recordingId: _recording.ToString()));

        finding.Should().Be(new GenreFinding(
            GenreFindingOutcome.Found,
            "Grunge",
            GenreProposalSource.MusicBrainzRecording,
            GenreLookupIdentification.MusicBrainzId,
            _recording));
        await _musicBrainz.DidNotReceiveWithAnyArgs().SearchRecordingsAsync(default!, default);
    }

    [Test]
    public async Task FindAsync_CertainSearch_IdentifiesTheRecording()
    {
        GivenSearch(new MusicBrainzRecording
        {
            Id = _recording,
            Score = 100,
            Title = "Lithium",
            Length = 257_000,
            ArtistCredit = [new MusicBrainzArtistCredit { Name = "Nirvana" }],
        });
        GivenRecordingGenres(_recording, "grunge");

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Identification.Should().Be(GenreLookupIdentification.Search);
        finding.RecordingId.Should().Be(_recording);
        finding.Genre.Should().Be("Grunge");
        await _fingerprinter.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);
    }

    [TestCase(80, "Lithium", "Nirvana", 257_000, TestName = "FindAsync_UncertainSearchLowScore_UsesTheFingerprint")]
    [TestCase(
        100,
        "Lithium (Live)",
        "Nirvana",
        257_000,
        TestName = "FindAsync_UncertainSearchOtherTitle_UsesTheFingerprint")]
    [TestCase(
        100,
        "Lithium",
        "Nirvanna",
        257_000,
        TestName = "FindAsync_UncertainSearchOtherArtist_UsesTheFingerprint")]
    [TestCase(100, "Lithium", "Nirvana", 300_000, TestName = "FindAsync_UncertainSearchOtherLength_UsesTheFingerprint")]
    public async Task FindAsync_UncertainSearch_UsesTheFingerprint(int score, string title, string artist, long length)
    {
        GivenSearch(new MusicBrainzRecording
        {
            Id = _recording,
            Score = score,
            Title = title,
            Length = length,
            ArtistCredit = [new MusicBrainzArtistCredit { Name = artist }],
        });
        GivenKey(ExternalService.AcoustId);
        GivenFingerprint(new AcoustIdMatch(0.95, [_fingerprinted]));
        GivenRecordingGenres(_fingerprinted, "grunge");

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Identification.Should().Be(GenreLookupIdentification.Fingerprint);
        finding.RecordingId.Should().Be(_fingerprinted);
        finding.Source.Should().Be(GenreProposalSource.MusicBrainzRecording);
        await _acoustId.Received(1).LookUpAsync(
            "AQAAprint",
            TimeSpan.FromSeconds(257),
            "key-AcoustId",
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task FindAsync_FingerprintMatchBelowTheScore_IsNotUsed()
    {
        GivenKey(ExternalService.AcoustId);
        GivenFingerprint(new AcoustIdMatch(0.5, [_fingerprinted]));

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Outcome.Should().Be(GenreFindingOutcome.NotFound);
        finding.RecordingId.Should().BeNull();
        await _musicBrainz.DidNotReceiveWithAnyArgs().GetRecordingAsync(default, default);
    }

    [Test]
    public async Task FindAsync_WithoutAcoustIdKey_DoesNotFingerprint()
    {
        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Outcome.Should().Be(GenreFindingOutcome.NotFound);
        await _fingerprinter.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);
        await _acoustId.DidNotReceiveWithAnyArgs().LookUpAsync(default!, default, default!, default);
    }

    [Test]
    public async Task FindAsync_FingerprintToolMissing_SkipsTheStep()
    {
        GivenKey(ExternalService.AcoustId);
        _fingerprinter.CreateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((AudioFingerprint?)null);

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Outcome.Should().Be(GenreFindingOutcome.NotFound);
        await _acoustId.DidNotReceiveWithAnyArgs().LookUpAsync(default!, default, default!, default);
    }

    [Test]
    public async Task FindAsync_RecordingWithoutGenres_UsesTheReleaseGroup()
    {
        GivenRecordingGenres(_recording);
        _musicBrainz.GetReleaseGroupGenresAsync(_releaseGroup, Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<OnlineGenre>>([new OnlineGenre("alternative rock", 4)]));

        GenreFinding finding = await _finder.FindAsync(Track(recordingId: _recording.ToString()));

        finding.Genre.Should().Be("Alternative rock");
        finding.Source.Should().Be(GenreProposalSource.MusicBrainzReleaseGroup);
        await _musicBrainz.DidNotReceiveWithAnyArgs().GetArtistGenresAsync(default, default);
        await _repository.Received(1).SaveCachedAsync(
            $"musicbrainz:release-group:{_releaseGroup}",
            Arg.Is<IReadOnlyList<string>>(names => names.SequenceEqual(new[] { "alternative rock" })),
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task FindAsync_ReleaseGroupWithoutGenres_UsesTheArtist()
    {
        GivenRecordingGenres(_recording);
        _musicBrainz.GetArtistGenresAsync(_artist, Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<OnlineGenre>>([new OnlineGenre("grunge", 20)]));

        GenreFinding finding = await _finder.FindAsync(Track(recordingId: _recording.ToString()));

        finding.Source.Should().Be(GenreProposalSource.MusicBrainzArtist);
        Received.InOrder(() =>
        {
            _musicBrainz.GetRecordingAsync(_recording, Arg.Any<CancellationToken>());
            _musicBrainz.GetReleaseGroupGenresAsync(_releaseGroup, Arg.Any<CancellationToken>());
            _musicBrainz.GetArtistGenresAsync(_artist, Arg.Any<CancellationToken>());
        });
    }

    [Test]
    public async Task FindAsync_KeptAnswer_IsNotAskedAgain()
    {
        GivenRecordingGenres(_recording);
        _repository.FindCachedAsync(
                $"musicbrainz:release-group:{_releaseGroup}",
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(["grunge"]);

        GenreFinding finding = await _finder.FindAsync(Track(recordingId: _recording.ToString()));

        finding.Source.Should().Be(GenreProposalSource.MusicBrainzReleaseGroup);
        await _musicBrainz.DidNotReceiveWithAnyArgs().GetReleaseGroupGenresAsync(default, default);
    }

    [Test]
    public async Task FindAsync_UnidentifiedTrack_UsesTheMusicBrainzArtistOfTheLibrary()
    {
        _musicBrainz.GetArtistGenresAsync(_artist, Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<OnlineGenre>>([new OnlineGenre("grunge", 20)]));

        GenreFinding finding = await _finder.FindAsync(Track(artistId: _artist));

        finding.Source.Should().Be(GenreProposalSource.MusicBrainzArtist);
        finding.Identification.Should().BeNull();
    }

    [Test]
    public async Task FindAsync_NoGenresAtMusicBrainz_UsesTheTagsOfTheTrackAtLastFmThatAreGenres()
    {
        GivenKey(ExternalService.LastFm);
        _lastFm.GetTrackTagsAsync("Nirvana", "Lithium", "key-LastFm", Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<OnlineGenre>>(
            [
                new OnlineGenre("seen live", 100),
                new OnlineGenre("favorites", 90),
                new OnlineGenre("90s", 80),
                new OnlineGenre("Hip-Hop", 5),
                new OnlineGenre("Grunge", 60),
            ]));

        GenreFinding finding = await _finder.FindAsync(Track());

        // "seen live", "favorites" and "90s" are no genres; "Hip-Hop" is too weak.
        finding.Should().Be(new GenreFinding(GenreFindingOutcome.Found, "Grunge", GenreProposalSource.LastFmTrack));
        await _lastFm.DidNotReceiveWithAnyArgs().GetArtistTagsAsync(default!, default!, default);
    }

    [Test]
    public async Task FindAsync_NoTagsOfTheTrack_UsesTheTagsOfTheArtist()
    {
        GivenKey(ExternalService.LastFm);
        _lastFm.GetArtistTagsAsync("Nirvana", "key-LastFm", Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<OnlineGenre>>([new OnlineGenre("hiphop", 100)]));

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Genre.Should().Be("Hip hop");
        finding.Source.Should().Be(GenreProposalSource.LastFmArtist);
        Received.InOrder(() =>
        {
            _lastFm.GetTrackTagsAsync("Nirvana", "Lithium", "key-LastFm", Arg.Any<CancellationToken>());
            _lastFm.GetArtistTagsAsync("Nirvana", "key-LastFm", Arg.Any<CancellationToken>());
        });
    }

    [Test]
    public async Task FindAsync_GenreOfTheLibrary_KeepsItsSpelling()
    {
        GivenRecordingGenres(_recording, "hip hop");
        _repository.FindGenreNameAsync("hiphop", Arg.Any<CancellationToken>()).Returns("Hip-Hop");

        GenreFinding finding = await _finder.FindAsync(Track(recordingId: _recording.ToString()));

        finding.Genre.Should().Be("Hip-Hop");
    }

    [Test]
    public async Task FindAsync_PlaceholderGenre_IsNeverProposed()
    {
        GivenRecordingGenres(_recording, "music", "rock");

        GenreFinding finding = await _finder.FindAsync(Track(recordingId: _recording.ToString()));

        finding.Genre.Should().Be("Rock");
    }

    [Test]
    public async Task FindAsync_WithoutLastFmKey_DoesNotAskLastFm()
    {
        await _finder.FindAsync(Track());

        await _lastFm.DidNotReceiveWithAnyArgs().GetTrackTagsAsync(default!, default!, default!, default);
        await _musicBrainz.DidNotReceiveWithAnyArgs().GetGenreNamesAsync(default);
    }

    [Test]
    public async Task FindAsync_DiscogsWithToken_UsesTheStyleBeforeTheGenre()
    {
        GivenKey(ExternalService.Discogs);
        _discogs.SearchReleasesAsync("Nirvana", "Lithium", "Nevermind", "key-Discogs", Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<DiscogsRelease>>([new DiscogsRelease(["Rock"], ["Grunge"])]));

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Should().Be(new GenreFinding(GenreFindingOutcome.Found, "Grunge", GenreProposalSource.Discogs));
    }

    [Test]
    public async Task FindAsync_WithoutDiscogsToken_DoesNotAskDiscogs()
    {
        await _finder.FindAsync(Track());

        await _discogs.DidNotReceiveWithAnyArgs().SearchReleasesAsync(default!, default!, default, default!, default);
    }

    [Test]
    public async Task FindAsync_NothingFound_LeavesTheGenreUnknown()
    {
        GivenKey(ExternalService.LastFm);
        GivenKey(ExternalService.Discogs);
        GivenKey(ExternalService.AcoustId);
        GivenFingerprint();

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Should().Be(new GenreFinding(GenreFindingOutcome.NotFound));
    }

    [Test]
    public async Task FindAsync_OptionalServiceFails_IsIncomplete()
    {
        GivenKey(ExternalService.Discogs);
        _discogs.SearchReleasesAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(OnlineResponse<IReadOnlyList<DiscogsRelease>>.Failed(OnlineStatus.RateLimited));

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Outcome.Should().Be(GenreFindingOutcome.Incomplete);
    }

    [Test]
    public async Task FindAsync_MusicBrainzFails_IsUnavailable()
    {
        _musicBrainz.SearchRecordingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(OnlineResponse<IReadOnlyList<MusicBrainzRecording>>.Failed(OnlineStatus.Unavailable));

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Outcome.Should().Be(GenreFindingOutcome.Unavailable);
        await _lastFm.DidNotReceiveWithAnyArgs().GetTrackTagsAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task FindAsync_LookupSwitchedOff_StopsAsDisabled()
    {
        _musicBrainz.SearchRecordingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(OnlineResponse<IReadOnlyList<MusicBrainzRecording>>.Failed(OnlineStatus.Disabled));

        GenreFinding finding = await _finder.FindAsync(Track());

        finding.Outcome.Should().Be(GenreFindingOutcome.Disabled);
    }

    [Test]
    public void AppliesAutomatically_EveryOnlineSource_IsApplied()
    {
        Enum.GetValues<GenreProposalSource>().Should().OnlyContain(source =>
            GenreProposalSources.AppliesAutomatically(source));
        GenreProposalSources.AppliesAutomatically((GenreProposalSource)999).Should().BeFalse();
    }

    private static GenreLookupTrackRow Track(string? recordingId = null, Guid? artistId = null)
    {
        return new GenreLookupTrackRow(
            Guid.NewGuid(),
            "Lithium",
            "Nirvana",
            "Nevermind",
            TimeSpan.FromSeconds(257),
            recordingId,
            artistId,
            Guid.NewGuid(),
            "Nirvana/Nevermind/Lithium.mp3");
    }

    private static MusicBrainzRecordingGenres Recording(Guid id, params string[] genres)
    {
        return new MusicBrainzRecordingGenres(
            id,
            [.. genres.Select(genre => new OnlineGenre(genre, 1))],
            [_releaseGroup],
            [_artist]);
    }

    private static OnlineResponse<T> Found<T>(T value)
    {
        return OnlineResponse<T>.Found(value);
    }

    private void GivenRecordingGenres(Guid id, params string[] genres)
    {
        _musicBrainz.GetRecordingAsync(id, Arg.Any<CancellationToken>()).Returns(Found(Recording(id, genres)));
    }

    private void GivenSearch(params MusicBrainzRecording[] results)
    {
        _musicBrainz.SearchRecordingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<MusicBrainzRecording>>(results));
    }

    private void GivenKey(ExternalService service)
    {
        _keys.GetAsync(service, Arg.Any<CancellationToken>()).Returns(new ServiceKeyValues(
            new Dictionary<ServiceKeyField, string> { [ServiceKeyField.ApiKey] = "key-" + service }));
    }

    private void GivenFingerprint(params AcoustIdMatch[] matches)
    {
        _fingerprinter.CreateAsync(_audioFile, Arg.Any<CancellationToken>())
            .Returns(new AudioFingerprint("AQAAprint", TimeSpan.FromSeconds(257)));
        _acoustId.LookUpAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Found<IReadOnlyList<AcoustIdMatch>>(matches));
    }
}
