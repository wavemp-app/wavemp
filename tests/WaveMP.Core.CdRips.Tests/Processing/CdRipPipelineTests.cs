using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.CdRips.Discs;
using WaveMP.Core.CdRips.Processing;
using WaveMP.Core.CdRips.Services;
using WaveMP.Core.CdRips.Tests.Databases;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Covers;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Testing.Media;

namespace WaveMP.Core.CdRips.Tests.Processing;

/// <summary>
/// A disc of two tracks (3 and 2 seconds) from the start of the rip to the songs in the library, with synthetic WAV
/// files and a simulated MusicBrainz.
/// </summary>
[TestFixture]
public class CdRipPipelineTests : CdRipDatabaseTestBase
{
    private static readonly DiscToc _toc = new(1, 150 + (5 * 75), [150, 150 + (3 * 75)]);
    private static readonly Guid _band = Guid.Parse("675c1c5e-5625-4a5e-97a2-b02aab5db2fc");

    protected override string DatabaseName => "wavemp_tests_cdrips_pipeline";

    [Test]
    public async Task Rip_DiscKnownToMusicBrainz_ImportsTaggedFlacFilesAndSetsTheFrontCover()
    {
        Guid userId = await AddUserAsync();
        MusicBrainzDiscRelease release = Release(_toc.DiscId());
        MusicBrainz.LookUpDiscAsync(_toc.DiscId(), _toc.LookupText(), Arg.Any<CancellationToken>())
            .Returns(OnlineResponse<IReadOnlyList<MusicBrainzDiscRelease>>.Found([release]));
        string picture = Path.Combine(Data.Path, "front.png");
        await TestMediaGenerator.CreateImageAsync(picture, 64, 64);
        byte[] front = await File.ReadAllBytesAsync(picture);
        Covers.DownloadAsync(release.Id, Arg.Any<CancellationToken>())
            .Returns(new ReleaseCoverDownload(front, null));

        CdRip rip = await StartAsync(userId, new CreateCdRipCommand(_toc, "Text Album", "Text Band"));
        await UploadAsync(rip.Id, userId, 1, await CreateWaveAsync("1.wav", 3));
        CdRipUploadResult last = await UploadAsync(rip.Id, userId, 2, await CreateWaveAsync("2.wav", 2));
        last.Rip!.Status.Should().Be(CdRipStatus.Queued);

        await ProcessNextAsync();

        rip = await FindAsync(rip.Id);
        rip.Status.Should().Be(CdRipStatus.Importing);
        rip.LookupStatus.Should().Be(CdRipLookupStatus.Matched);
        rip.MetadataSource.Should().Be(CdRipMetadataSource.MusicBrainz);
        rip.ReleaseId.Should().Be(release.Id);
        rip.AlbumTitle.Should().Be("Album");
        rip.Tracks.Select(track => track.Title).Should().Equal("First", "Second");
        List<ImportItem> imports = await ImportsAsync();
        imports.Should().HaveCount(2).And.OnlyContain(item => item.Origin == ImportOrigin.Cd
            && item.Status == ImportStatus.Queued
            && item.UserId == userId);
        imports.Select(item => item.FileName).Should().BeEquivalentTo("01 First.flac", "02 Second.flac");
        (await FinishAsync()).Should().BeTrue("the imports have not ended yet");

        foreach (ImportItem item in imports)
        {
            await ImportAsync(item.Id);
        }

        (await FinishAsync()).Should().BeFalse();
        rip = await FindAsync(rip.Id);
        rip.Status.Should().Be(CdRipStatus.Completed);
        rip.CoverStatus.Should().Be(CdRipCoverStatus.Saved);
        rip.AlbumId.Should().NotBeNull();
        Directory.Exists(Path.Combine(Data.Path, "cd-rips", rip.Id.ToString("N"))).Should().BeFalse();

        await using WaveMpDbContext dbContext = CreateDbContext();
        List<Track> tracks = await dbContext.Tracks.AsNoTracking()
            .Include(track => track.Artist)
            .Include(track => track.Album)
            .OrderBy(track => track.TrackNumber)
            .ToListAsync();
        tracks.Select(track => track.Title).Should().Equal("First", "Second");
        tracks.Should().OnlyContain(track => track.AlbumId == rip.AlbumId && track.Album!.Title == "Album");
        tracks[0].Artist!.Name.Should().Be("Band");
        tracks[0].Artist!.MusicBrainzArtistId.Should().Be(_band);
        tracks[0].Album!.MusicBrainzReleaseId.Should().Be(release.Id);
        string folder = Path.Combine(Media.Path, "Band", "Album");
        Directory.GetFiles(folder, "*.flac").Should().HaveCount(2);
        File.Exists(Path.Combine(folder, "cover.jpg")).Should().BeTrue();
        (await dbContext.Covers.AnyAsync(cover => cover.AlbumId == rip.AlbumId)).Should().BeTrue();
    }

    [Test]
    public async Task Rip_DiscUnknownToMusicBrainz_TakesTheCdText()
    {
        Guid userId = await AddUserAsync();
        CdRip rip = await StartAsync(
            userId,
            new CreateCdRipCommand(_toc, "Text Album", "Text Band", [new CdTextTrack(2, "Text Second", "Guest")]));
        await UploadAsync(rip.Id, userId, 1, await CreateWaveAsync("1.wav", 3));
        await UploadAsync(rip.Id, userId, 2, await CreateWaveAsync("2.wav", 2));

        await ProcessNextAsync();
        foreach (ImportItem item in await ImportsAsync())
        {
            await ImportAsync(item.Id);
        }

        await FinishAsync();

        rip = await FindAsync(rip.Id);
        rip.Status.Should().Be(CdRipStatus.Completed);
        rip.LookupStatus.Should().Be(CdRipLookupStatus.NoMatch);
        rip.MetadataSource.Should().Be(CdRipMetadataSource.CdText);
        rip.CoverStatus.Should().Be(CdRipCoverStatus.Skipped);
        rip.Tracks.Select(track => track.Title).Should().Equal(null, "Text Second");
        rip.Tracks.Select(track => track.Artist).Should().Equal("Text Band", "Guest");
        await Covers.DidNotReceiveWithAnyArgs().DownloadAsync(default, default);
        await using WaveMpDbContext dbContext = CreateDbContext();
        List<Track> tracks = await dbContext.Tracks.AsNoTracking()
            .Include(track => track.Album)
            .OrderBy(track => track.TrackNumber)
            .ToListAsync();
        tracks.Select(track => track.Title).Should().Equal("Track 01", "Text Second");
        tracks.Should().OnlyContain(track => track.Album!.Title == "Text Album");
    }

    [Test]
    public async Task Rip_OnlineLookupOff_IsSkippedAndTakesTheCdText()
    {
        MusicBrainz.LookUpDiscAsync(default!, default!, default)
            .ReturnsForAnyArgs(OnlineResponse<IReadOnlyList<MusicBrainzDiscRelease>>.Failed(OnlineStatus.Disabled));
        Guid userId = await AddUserAsync();
        CdRip rip = await StartAsync(userId, new CreateCdRipCommand(_toc, "Text Album", "Text Band"));
        await UploadAsync(rip.Id, userId, 1, await CreateWaveAsync("1.wav", 3));
        await UploadAsync(rip.Id, userId, 2, await CreateWaveAsync("2.wav", 2));

        await ProcessNextAsync();

        rip = await FindAsync(rip.Id);
        rip.LookupStatus.Should().Be(CdRipLookupStatus.Skipped);
        rip.MetadataSource.Should().Be(CdRipMetadataSource.CdText);
        rip.AlbumArtist.Should().Be("Text Band");
    }

    [Test]
    public async Task Rip_AlbumWithAPicture_KeepsThePicture()
    {
        Guid userId = await AddUserAsync();
        MusicBrainzDiscRelease release = Release(_toc.DiscId());
        MusicBrainz.LookUpDiscAsync(default!, default!, default)
            .ReturnsForAnyArgs(OnlineResponse<IReadOnlyList<MusicBrainzDiscRelease>>.Found([release]));
        string picture = Path.Combine(Data.Path, "front.png");
        await TestMediaGenerator.CreateImageAsync(picture, 64, 64);
        byte[] front = await File.ReadAllBytesAsync(picture);
        Covers.DownloadAsync(default, default)
            .ReturnsForAnyArgs(new ReleaseCoverDownload(front, null));
        string folder = Path.Combine(Media.Path, "Band", "Album");
        Directory.CreateDirectory(folder);
        await TestMediaGenerator.CreateImageAsync(Path.Combine(folder, "cover.jpg"), 32, 32);
        byte[] before = await File.ReadAllBytesAsync(Path.Combine(folder, "cover.jpg"));
        CdRip rip = await StartAsync(userId, new CreateCdRipCommand(_toc));
        await UploadAsync(rip.Id, userId, 1, await CreateWaveAsync("1.wav", 3));
        await UploadAsync(rip.Id, userId, 2, await CreateWaveAsync("2.wav", 2));

        await ProcessNextAsync();
        foreach (ImportItem item in await ImportsAsync())
        {
            await ImportAsync(item.Id);
        }

        await FinishAsync();

        (await FindAsync(rip.Id)).CoverStatus.Should().Be(CdRipCoverStatus.AlbumHasCover);
        (await File.ReadAllBytesAsync(Path.Combine(folder, "cover.jpg"))).Should().Equal(before);
    }

    [Test]
    public async Task UploadTrackAsync_FilesThatDoNotFit_AreRejectedAndTheRipKeepsWaiting()
    {
        Guid userId = await AddUserAsync();
        CdRip rip = await StartAsync(userId, new CreateCdRipCommand(_toc));

        (await UploadAsync(rip.Id, userId, 3, await CreateWaveAsync("1.wav", 3))).Status
            .Should().Be(CdRipUploadStatus.TrackNotFound);
        (await UploadAsync(rip.Id, userId, 1, await CreateWaveAsync("mono.wav", 3, "-ac", "1", "-c:a", "pcm_s16le")))
            .Status.Should().Be(CdRipUploadStatus.NotCdAudio);
        (await UploadAsync(rip.Id, userId, 1, await CreateWaveAsync("short.wav", 2))).Status
            .Should().Be(CdRipUploadStatus.LengthMismatch);
        (await UploadAsync(rip.Id, userId, 2, await CreateWaveAsync("long.wav", 12))).Status
            .Should().Be(CdRipUploadStatus.TooLarge);
        string text = Path.Combine(Data.Path, "sources", "notes.wav");
        await File.WriteAllTextAsync(text, "no audio");
        (await UploadAsync(rip.Id, userId, 1, text)).Status.Should().Be(CdRipUploadStatus.NotWave);
        (await UploadAsync(rip.Id, Guid.NewGuid(), 1, await CreateWaveAsync("1.wav", 3))).Status
            .Should().Be(CdRipUploadStatus.NotFound);

        rip = await FindAsync(rip.Id);
        rip.Status.Should().Be(CdRipStatus.Uploading);
        rip.Tracks.Should().OnlyContain(track => track.WavBytes == null);
        Directory.GetFiles(Path.Combine(Data.Path, "cd-rips", rip.Id.ToString("N"))).Should().BeEmpty();
    }

    [Test]
    public async Task UploadTrackAsync_TrackSentAgain_ReplacesItsFileAndCompleteRipsTakeNoMore()
    {
        Guid userId = await AddUserAsync();
        CdRip rip = await StartAsync(userId, new CreateCdRipCommand(_toc));
        string first = await CreateWaveAsync("1.wav", 3);

        (await UploadAsync(rip.Id, userId, 1, first)).Rip!.Status.Should().Be(CdRipStatus.Uploading);
        (await UploadAsync(rip.Id, userId, 1, first)).Rip!.Status.Should().Be(CdRipStatus.Uploading);
        (await UploadAsync(rip.Id, userId, 2, await CreateWaveAsync("2.wav", 2))).Rip!.Status
            .Should().Be(CdRipStatus.Queued);

        (await UploadAsync(rip.Id, userId, 1, first)).Status.Should().Be(CdRipUploadStatus.NotUploading);
        long second = new FileInfo(Path.Combine(Data.Path, "sources", "2.wav")).Length;
        (await FindAsync(rip.Id)).Tracks.Select(track => track.WavBytes)
            .Should().Equal(new FileInfo(first).Length, second);
    }

    [Test]
    public async Task CreateAsync_InvalidDisc_IsRejected()
    {
        Guid userId = await AddUserAsync();

        CdRipCreateResult toc = await InScopeAsync(services => services.GetRequiredService<ICdRipService>()
            .CreateAsync(userId, new CreateCdRipCommand(new DiscToc(1, 300, [150, 300]))));
        CdRipCreateResult text = await InScopeAsync(services => services.GetRequiredService<ICdRipService>()
            .CreateAsync(userId, new CreateCdRipCommand(_toc, Tracks: [new CdTextTrack(3, "Bonus", null)])));

        toc.Status.Should().Be(CdRipCreateStatus.InvalidToc);
        toc.TocProblem.Should().Be(DiscTocProblem.LeadOutOutOfRange);
        text.Status.Should().Be(CdRipCreateStatus.InvalidCdTextTrack);
        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.CdRips.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task CreateAsync_Disc_ComputesTheDiscIdAndTheTracks()
    {
        Guid userId = await AddUserAsync();

        CdRip rip = await StartAsync(
            userId,
            new CreateCdRipCommand(_toc, " Album\u0007 ", null, [new CdTextTrack(1, "Café", null)]));

        rip.DiscId.Should().Be(_toc.DiscId());
        rip.Status.Should().Be(CdRipStatus.Uploading);
        rip.CdTextAlbumTitle.Should().Be("Album");
        rip.Tracks.Select(track => (track.Number, track.Offset, track.Sectors))
            .Should().Equal((1, 150, 225), (2, 375, 150));
        rip.Tracks[0].CdTextTitle.Should().Be("Café");
    }

    [Test]
    public async Task CleanUpAsync_StaleUpload_FailsAndDeletesItsFiles()
    {
        Guid userId = await AddUserAsync();
        CdRip rip = await StartAsync(userId, new CreateCdRipCommand(_toc));
        await UploadAsync(rip.Id, userId, 1, await CreateWaveAsync("1.wav", 3));

        Now += TimeSpan.FromHours(25);
        await InScopeAsync(services => services.GetRequiredService<ICdRipProcessor>().CleanUpAsync());

        rip = await FindAsync(rip.Id);
        rip.Status.Should().Be(CdRipStatus.Failed);
        rip.ErrorCode.Should().Be(CdRipErrorCode.UploadExpired);
        Directory.Exists(Path.Combine(Data.Path, "cd-rips", rip.Id.ToString("N"))).Should().BeFalse();
    }

    [Test]
    public async Task RemoveAsync_RipThatWaitsForItsImports_IsInProgressAndAWaitingRipIsRemoved()
    {
        Guid userId = await AddUserAsync();
        CdRipViewer viewer = new(userId, IsAdmin: false);
        CdRip importing = await StartAsync(userId, new CreateCdRipCommand(_toc));
        await UploadAsync(importing.Id, userId, 1, await CreateWaveAsync("1.wav", 3));
        await UploadAsync(importing.Id, userId, 2, await CreateWaveAsync("2.wav", 2));
        await ProcessNextAsync();
        CdRip waiting = await StartAsync(userId, new CreateCdRipCommand(_toc));
        await UploadAsync(waiting.Id, userId, 1, await CreateWaveAsync("1.wav", 3));

        CdRipRemoveStatus busy = await InScopeAsync(services => services.GetRequiredService<ICdRipService>()
            .RemoveAsync(importing.Id, viewer));
        CdRipRemoveStatus removed = await InScopeAsync(services => services.GetRequiredService<ICdRipService>()
            .RemoveAsync(waiting.Id, viewer));

        busy.Should().Be(CdRipRemoveStatus.InProgress);
        removed.Should().Be(CdRipRemoveStatus.Removed);
        Directory.Exists(Path.Combine(Data.Path, "cd-rips", waiting.Id.ToString("N"))).Should().BeFalse();
    }

    [Test]
    public async Task ProcessAsync_WaveFileGone_FailsTheRip()
    {
        Guid userId = await AddUserAsync();
        CdRip rip = await StartAsync(userId, new CreateCdRipCommand(_toc));
        await UploadAsync(rip.Id, userId, 1, await CreateWaveAsync("1.wav", 3));
        await UploadAsync(rip.Id, userId, 2, await CreateWaveAsync("2.wav", 2));
        File.Delete(Path.Combine(Data.Path, "cd-rips", rip.Id.ToString("N"), "02.wav"));

        await ProcessNextAsync();

        rip = await FindAsync(rip.Id);
        rip.Status.Should().Be(CdRipStatus.Failed);
        rip.ErrorCode.Should().Be(CdRipErrorCode.TrackMissing);
        (await ImportsAsync()).Should().BeEmpty();
    }

    private async Task<CdRip> StartAsync(Guid userId, CreateCdRipCommand command)
    {
        CdRipCreateResult result = await InScopeAsync(services => services.GetRequiredService<ICdRipService>()
            .CreateAsync(userId, command));
        result.Status.Should().Be(CdRipCreateStatus.Created);
        return result.Rip!;
    }

    private async Task<List<ImportItem>> ImportsAsync()
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        return await dbContext.ImportItems.AsNoTracking().OrderBy(item => item.FileName).ToListAsync();
    }

    private static MusicBrainzDiscRelease Release(string discId)
    {
        MusicBrainzCredit band = new()
        {
            Name = "Band",
            Artist = new MusicBrainzCreditArtist { Id = _band, Name = "Band" },
        };
        return new MusicBrainzDiscRelease
        {
            Id = Guid.NewGuid(),
            Title = "Album",
            Status = "Official",
            Date = "1999-03-01",
            ArtistCredit = [band],
            CoverArtArchive = new MusicBrainzCoverArtInfo { Front = true },
            Media =
            [
                new MusicBrainzDiscMedium
                {
                    Position = 1,
                    Format = "CD",
                    Discs = [new MusicBrainzDisc { Id = discId }],
                    Tracks =
                    [
                        .. new[] { "First", "Second" }.Select((title, index) => new MusicBrainzDiscTrack
                        {
                            Id = Guid.NewGuid(),
                            Position = index + 1,
                            Title = title,
                            ArtistCredit = [band],
                            Recording = new MusicBrainzDiscRecording { Id = Guid.NewGuid(), Title = title },
                        }),
                    ],
                },
            ],
        };
    }
}
