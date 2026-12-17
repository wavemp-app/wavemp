using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WaveMP.Core.Metadata.Options;
using WaveMP.Core.Metadata.Probes;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Metadata.Tests.Probes;

/// <summary>
/// Decodes the start of synthetic media files and of damaged files with fixed content through ffprobe.
/// </summary>
[TestFixture]
[Category("Media")]
public class FfprobeMediaProberTests
{
    private TemporaryDirectory _directory = null!;
    private FfprobeMediaProber _prober = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = new TemporaryDirectory();
        _prober = new FfprobeMediaProber(
            Microsoft.Extensions.Options.Options.Create(new MetadataOptions { FfprobePath = FfmpegTool.FfprobePath }),
            NullLogger<FfprobeMediaProber>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        _directory.Dispose();
    }

    [TestCase(AudioFormat.Mp3, "mp3")]
    [TestCase(AudioFormat.Flac, "flac")]
    [TestCase(AudioFormat.M4a, "m4a")]
    [TestCase(AudioFormat.Opus, "opus")]
    [TestCase(AudioFormat.Wav, "wav")]
    public async Task DecodeStartAsync_Audio_DecodesSound(AudioFormat format, string extension)
    {
        string path = _directory.Combine($"song.{extension}");
        await TestMediaGenerator.CreateAudioAsync(path, format, new TestTags { Title = "Song" });

        DecodedFrames? frames = await _prober.DecodeStartAsync(path);

        frames.Should().NotBeNull();
        frames!.Audio.Should().BePositive();
        frames.Video.Should().Be(0);
    }

    [TestCase(VideoFormat.Mkv, "mkv")]
    [TestCase(VideoFormat.Mp4, "mp4")]
    public async Task DecodeStartAsync_Video_DecodesPicturesAndSound(VideoFormat format, string extension)
    {
        string path = _directory.Combine($"clip.{extension}");
        await TestMediaGenerator.CreateVideoAsync(path, format, 320, 240);

        DecodedFrames? frames = await _prober.DecodeStartAsync(path);

        frames.Should().NotBeNull();
        frames!.Video.Should().BePositive();
        frames.Audio.Should().BePositive();
    }

    [TestCase("broken.mp3")]
    [TestCase("broken.flac")]
    [TestCase("broken.m4a")]
    [TestCase("broken.ogg")]
    [TestCase("broken.wav")]
    [TestCase("broken.mkv")]
    [TestCase("broken.mp4")]
    public async Task DecodeStartAsync_DamagedFile_DecodesNothing(string name)
    {
        string path = _directory.Combine(name);
        TestMediaGenerator.CreateCorruptFile(path, 64 * 1024);

        DecodedFrames? frames = await _prober.DecodeStartAsync(path);

        (frames ?? new DecodedFrames(0, 0)).Should().Be(new DecodedFrames(0, 0));
    }

    [Test]
    public async Task DecodeStartAsync_FlacWithAValidHeaderOnly_DecodesNothingAlthoughTheStreamIsReported()
    {
        string path = _directory.Combine("header.flac");
        TestMediaGenerator.CreateFlacWithoutAudio(path);

        MediaProbeResult? probe = await _prober.ProbeAsync(path);
        DecodedFrames? frames = await _prober.DecodeStartAsync(path);

        probe!.Audio!.Codec.Should().Be("flac");
        probe.Audio.SampleRate.Should().Be(44100);
        probe.Duration.Should().Be(TimeSpan.FromSeconds(10));
        (frames ?? new DecodedFrames(0, 0)).Should().Be(new DecodedFrames(0, 0));
    }
}
