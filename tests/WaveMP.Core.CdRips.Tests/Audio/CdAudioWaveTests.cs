using System.Buffers.Binary;
using AwesomeAssertions;
using WaveMP.Core.CdRips.Audio;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Core.CdRips.Tests.Audio;

[TestFixture]
public class CdAudioWaveTests
{
    private TemporaryDirectory _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = new TemporaryDirectory();
    }

    [TearDown]
    public void TearDown()
    {
        _folder.Dispose();
    }

    [Test]
    public async Task Read_CdAudioOfFfmpeg_CountsTheBytesOfTheAudio()
    {
        // ffmpeg writes a chunk LIST before the audio, which is skipped.
        string path = await CreateWaveAsync("cd.wav", "-ac", "2", "-ar", "44100", "-c:a", "pcm_s16le");

        CdAudioWaveInfo info = CdAudioWave.Read(path);

        info.Status.Should().Be(CdAudioWaveStatus.CdAudio);
        info.AudioBytes.Should().Be(2 * 44_100 * 4);
    }

    [TestCase("-ac", "1", "-ar", "44100", "-c:a", "pcm_s16le")]
    [TestCase("-ac", "2", "-ar", "48000", "-c:a", "pcm_s16le")]
    [TestCase("-ac", "2", "-ar", "44100", "-c:a", "pcm_s24le")]
    [TestCase("-ac", "2", "-ar", "44100", "-c:a", "pcm_f32le")]
    public async Task Read_OtherAudio_IsNoCdAudio(params string[] codec)
    {
        string path = await CreateWaveAsync("other.wav", codec);

        CdAudioWave.Read(path).Status.Should().Be(CdAudioWaveStatus.NotCdAudio);
    }

    [Test]
    public async Task Read_FlacFile_IsNoWave()
    {
        string path = Path.Combine(_folder.Path, "song.flac");
        await TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Flac, tags: null, durationSeconds: 1);

        CdAudioWave.Read(path).Status.Should().Be(CdAudioWaveStatus.NotWave);
    }

    [Test]
    public void Read_ExtensiblePcmWithUnknownDataSize_CountsUpToTheEndOfTheFile()
    {
        using MemoryStream stream = new();
        stream.Write("RIFF"u8);
        stream.Write(new byte[4]);
        stream.Write("WAVE"u8);
        stream.Write("fmt "u8);
        byte[] format = new byte[40];
        BinaryPrimitives.WriteUInt16LittleEndian(format, 0xFFFE);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(2), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(format.AsSpan(4), 44_100);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(14), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(24), 1);
        stream.Write(BitConverter.GetBytes(format.Length));
        stream.Write(format);
        stream.Write("data"u8);
        stream.Write(BitConverter.GetBytes(uint.MaxValue));
        stream.Write(new byte[2352 * 3]);
        stream.Position = 0;

        CdAudioWaveInfo info = CdAudioWave.Read(stream);

        info.Status.Should().Be(CdAudioWaveStatus.CdAudio);
        info.AudioBytes.Should().Be(2352 * 3);
    }

    [Test]
    public void Read_DataBeforeFormat_IsNoWave()
    {
        using MemoryStream stream = new();
        stream.Write("RIFF"u8);
        stream.Write(new byte[4]);
        stream.Write("WAVE"u8);
        stream.Write("data"u8);
        stream.Write(BitConverter.GetBytes(16));
        stream.Write(new byte[16]);
        stream.Position = 0;

        CdAudioWave.Read(stream).Status.Should().Be(CdAudioWaveStatus.NotWave);
    }

    private async Task<string> CreateWaveAsync(string name, params string[] codec)
    {
        string path = Path.Combine(_folder.Path, name);
        await FfmpegTool.RunAsync(
            ["-f", "lavfi", "-i", "sine=frequency=440:sample_rate=44100:duration=2", .. codec, path]);
        return path;
    }
}
