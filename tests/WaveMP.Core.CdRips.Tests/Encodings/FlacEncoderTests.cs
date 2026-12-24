using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.CdRips.Encodings;
using WaveMP.Core.CdRips.Extensions;
using WaveMP.Core.CdRips.Metadata;
using WaveMP.Core.Transcoding.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Core.CdRips.Tests.Encodings;

/// <summary>
/// Encodes synthetic WAV files with the real ffmpeg and reads the tags back with TagLib#.
/// </summary>
[TestFixture]
public class FlacEncoderTests
{
    private TemporaryDirectory _folder = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = new TemporaryDirectory();
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Transcoding:FfmpegPath"] = FfmpegTool.FfmpegPath,
                ["DATA_PATH"] = _folder.Path,
            })
            .Build();
        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddWaveMpTranscoding();
        services.AddWaveMpCdRips();
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        _folder.Dispose();
    }

    [Test]
    public async Task EncodeAsync_Track_WritesFlacWithTheTagsOfMusicBrainzPicard()
    {
        string wave = await CreateWaveAsync();
        string flac = Path.Combine(_folder.Path, "01.flac");
        var band = Guid.NewGuid();
        var guest = Guid.NewGuid();
        var recording = Guid.NewGuid();
        var release = Guid.NewGuid();
        DiscMetadata disc = new(
            "Album",
            new DiscCredit("Band", ["Band"], [band]),
            "1999-03-01",
            DiscNumber: 2,
            DiscCount: 2,
            release,
            IsCompilation: false,
            new Dictionary<int, DiscTrackMetadata>());
        DiscTrackMetadata track = new(
            1,
            "Först",
            new DiscCredit("Band & Guest", ["Band", "Guest"], [band, guest]),
            recording,
            Guid.NewGuid());

        FlacEncodeStatus status = await Encoder().EncodeAsync(
            wave,
            flac,
            new FlacTags(disc, track, 1, 12, "PQ02DnwdDaxgWEFSpAzI_IVBL3o-"));

        status.Should().Be(FlacEncodeStatus.Encoded);
        using var file = TagLib.File.Create(flac);
        file.Properties.AudioSampleRate.Should().Be(44_100);
        file.Should().BeOfType<TagLib.Flac.File>();
        var comment = (TagLib.Ogg.XiphComment)file.GetTag(TagLib.TagTypes.Xiph);
        comment.Title.Should().Be("Först");
        comment.GetField("ARTIST").Should().Equal("Band & Guest");
        comment.GetField("ARTISTS").Should().Equal("Band", "Guest");
        comment.GetField("MUSICBRAINZ_ARTISTID").Should().Equal(band.ToString("D"), guest.ToString("D"));
        comment.Album.Should().Be("Album");
        comment.GetField("ALBUMARTIST").Should().Equal("Band");
        comment.GetField("ALBUMARTISTS").Should().BeEmpty();
        comment.Track.Should().Be(1);
        comment.TrackCount.Should().Be(12);
        comment.Disc.Should().Be(2);
        comment.DiscCount.Should().Be(2);
        comment.Year.Should().Be(1999);
        comment.MusicBrainzTrackId.Should().Be(recording.ToString("D"));
        comment.MusicBrainzReleaseId.Should().Be(release.ToString("D"));
        comment.MusicBrainzDiscId.Should().Be("PQ02DnwdDaxgWEFSpAzI_IVBL3o-");
        File.Exists(wave).Should().BeTrue("the WAV file stays until the track is handed over");
    }

    [Test]
    public async Task EncodeAsync_NoTags_WritesOnlyTheNumbersAndTheDiscId()
    {
        string wave = await CreateWaveAsync();
        string flac = Path.Combine(_folder.Path, "01.flac");

        FlacEncodeStatus status = await Encoder().EncodeAsync(
            wave,
            flac,
            new FlacTags(DiscMetadata.Empty, DiscMetadata.Empty.TrackOf(1), 1, 1, "x"));

        status.Should().Be(FlacEncodeStatus.Encoded);
        using var file = TagLib.File.Create(flac);
        var comment = (TagLib.Ogg.XiphComment)file.GetTag(TagLib.TagTypes.Xiph);
        comment.Title.Should().BeNull();
        comment.GetField("ARTIST").Should().BeEmpty();
        comment.Track.Should().Be(1);
    }

    [Test]
    public async Task EncodeAsync_NoWave_Fails()
    {
        string wave = Path.Combine(_folder.Path, "broken.wav");
        TestMediaGenerator.CreateCorruptFile(wave);
        string flac = Path.Combine(_folder.Path, "01.flac");

        FlacEncodeStatus status = await Encoder().EncodeAsync(
            wave,
            flac,
            new FlacTags(DiscMetadata.Empty, DiscMetadata.Empty.TrackOf(1), 1, 1, "x"));

        status.Should().Be(FlacEncodeStatus.Failed);
        File.Exists(flac).Should().BeFalse();
    }

    private IFlacEncoder Encoder()
    {
        return _services.GetRequiredService<IFlacEncoder>();
    }

    private async Task<string> CreateWaveAsync()
    {
        string path = Path.Combine(_folder.Path, "01.wav");
        await FfmpegTool.RunAsync(
            "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=44100:duration=1",
            "-ac", "2", "-c:a", "pcm_s16le", path);
        return path;
    }
}
