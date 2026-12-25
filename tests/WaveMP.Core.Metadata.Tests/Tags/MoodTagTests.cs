using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Metadata.Options;
using WaveMP.Core.Metadata.Probes;
using WaveMP.Core.Metadata.Readers;
using WaveMP.Core.Metadata.Tags;
using WaveMP.Data.Entities;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Metadata.Tests.Tags;

/// <summary>
/// Reads and writes the mood of synthetic media files created with ffmpeg: Vorbis comment MOOD, ID3v2 TMOO and
/// TXXX:MOOD, the MP4 field MOOD and, for videos, the tags ffprobe reports.
/// </summary>
[TestFixture]
[Category("Media")]
public class MoodTagTests
{
    private static readonly TestTags _tags = new()
    {
        Title = "Blood in the Cut",
        Artist = "K.Flay",
        Album = "Solutions",
        Genre = "Alternative",
    };

    private TemporaryDirectory _directory = null!;
    private MediaMetadataReader _reader = null!;
    private TagLibTagWriter _writer = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = new TemporaryDirectory();
        _reader = new MediaMetadataReader(new TagLibTagReader(), CreateProber(), new FileWriteAccess());
        _writer = new TagLibTagWriter(NullLogger<TagLibTagWriter>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        _directory.Dispose();
    }

    // MP3: the user text frame TXXX:MOOD that ffmpeg writes into ID3v2.3; FLAC and Ogg: the Vorbis comment MOOD.
    [TestCase(AudioFormat.Mp3, "mp3")]
    [TestCase(AudioFormat.Flac, "flac")]
    [TestCase(AudioFormat.Opus, "opus")]
    public async Task ReadAsync_AudioWithMood_ReadsTheMood(AudioFormat format, string extension)
    {
        string path = _directory.Combine($"song.{extension}");
        await TestMediaGenerator.CreateAudioAsync(path, format, _tags with { Mood = "  Energetic " });

        MediaFileMetadata metadata = await _reader.ReadAsync(path, MediaFileKind.Audio);

        metadata.Tags.Mood.Should().Be("Energetic");
        metadata.Tags.Genre.Should().Be("Alternative");
    }

    [TestCase(AudioFormat.Mp3, "mp3")]
    [TestCase(AudioFormat.Flac, "flac")]
    [TestCase(AudioFormat.M4a, "m4a")]
    public async Task ReadAsync_AudioWithoutMood_HasNoMood(AudioFormat format, string extension)
    {
        string path = _directory.Combine($"song.{extension}");
        await TestMediaGenerator.CreateAudioAsync(path, format, _tags);

        MediaFileMetadata metadata = await _reader.ReadAsync(path, MediaFileKind.Audio);

        metadata.Tags.Mood.Should().BeNull();
    }

    [Test]
    public async Task ReadAsync_VideoWithMood_ReadsTheMoodThroughFfprobe()
    {
        string path = _directory.Combine("clip.mkv");
        await TestMediaGenerator.CreateVideoAsync(path, VideoFormat.Mkv, 320, 240, _tags with { Mood = "Dreamy" });

        MediaFileMetadata metadata = await _reader.ReadAsync(path, MediaFileKind.Video);

        metadata.Tags.Mood.Should().Be("Dreamy");
    }

    // ID3v2.4 separates several values; ID3v2.3 has no separator of its own, so its text stays one value.
    [TestCase((byte)3, "Happy/Uplifting")]
    [TestCase((byte)4, "Happy")]
    public async Task ReadAsync_Mp3WithTmooFrame_PrefersItToTheUserTextFrame(byte version, string expected)
    {
        // Taggers write TMOO, also into ID3v2.3 tags; the user text frame of ffmpeg holds an older value here.
        string path = _directory.Combine("tmoo.mp3");
        await TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Mp3, _tags with { Mood = "Old Mood" });
        using (var file = TagLib.File.Create(path))
        {
            var tag = (TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2, true);
            tag.Version = version;
            TagLib.Id3v2.TextInformationFrame.Get(tag, "TMOO", true).Text = ["Happy", "Uplifting"];
            file.Save();
        }

        MediaFileMetadata metadata = await _reader.ReadAsync(path, MediaFileKind.Audio);

        metadata.Tags.Mood.Should().Be(expected);
    }

    [Test]
    public async Task ReadAsync_Mp3WithLowerCaseUserTextFrame_ReadsTheMood()
    {
        string path = _directory.Combine("lower.mp3");
        await TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Mp3, _tags);
        using (var file = TagLib.File.Create(path))
        {
            var tag = (TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2, true);
            TagLib.Id3v2.UserTextInformationFrame.Get(tag, "mood", true).Text = ["Calm"];
            file.Save();
        }

        MediaFileMetadata metadata = await _reader.ReadAsync(path, MediaFileKind.Audio);

        metadata.Tags.Mood.Should().Be("Calm");
    }

    [Test]
    public async Task ReadAsync_M4aWithMoodField_ReadsTheMood()
    {
        // ffmpeg writes no mood into MP4 files, so the field is set with TagLib# as taggers write it.
        string path = _directory.Combine("song.m4a");
        await TestMediaGenerator.CreateAudioAsync(path, AudioFormat.M4a, _tags);
        using (var file = TagLib.File.Create(path))
        {
            ((TagLib.Mpeg4.AppleTag)file.GetTag(TagLib.TagTypes.Apple, true))
                .SetDashBox("com.apple.iTunes", "MOOD", "Melancholic");
            file.Save();
        }

        MediaFileMetadata metadata = await _reader.ReadAsync(path, MediaFileKind.Audio);

        metadata.Tags.Mood.Should().Be("Melancholic");
    }

    [TestCase(AudioFormat.Mp3, "mp3")]
    [TestCase(AudioFormat.Flac, "flac")]
    [TestCase(AudioFormat.M4a, "m4a")]
    [TestCase(AudioFormat.Opus, "opus")]
    [TestCase(AudioFormat.Wav, "wav")]
    public async Task Write_Mood_CanBeReadBackAndKeepsTheOtherTags(AudioFormat format, string extension)
    {
        string path = _directory.Combine($"song.{extension}");
        await TestMediaGenerator.CreateAudioAsync(path, format, _tags);
        MediaFileMetadata before = await _reader.ReadAsync(path, MediaFileKind.Audio);

        TagWriteStatus status = _writer.Write(
            path,
            MediaFileKind.Audio,
            new TagChanges { Mood = new TagChange<string?>("Feel-Good") });

        status.Should().Be(TagWriteStatus.Written);
        MediaFileMetadata after = await _reader.ReadAsync(path, MediaFileKind.Audio);
        after.Tags.Should().BeEquivalentTo(before.Tags with { Mood = "Feel-Good" });
        _writer.ReadSnapshot(path).Snapshot!.Moods.Should().Equal("Feel-Good");
    }

    [TestCase(AudioFormat.Mp3, "mp3")]
    [TestCase(AudioFormat.Flac, "flac")]
    [TestCase(AudioFormat.Opus, "opus")]
    public async Task Write_NullMood_RemovesTheMood(AudioFormat format, string extension)
    {
        string path = _directory.Combine($"song.{extension}");
        await TestMediaGenerator.CreateAudioAsync(path, format, _tags with { Mood = "Sad" });

        _writer.Write(path, MediaFileKind.Audio, new TagChanges { Mood = new TagChange<string?>(null) })
            .Should().Be(TagWriteStatus.Written);

        MediaFileMetadata after = await _reader.ReadAsync(path, MediaFileKind.Audio);
        after.Tags.Mood.Should().BeNull();
        after.Tags.Title.Should().Be("Blood in the Cut");
        _writer.ReadSnapshot(path).Snapshot!.Moods.Should().BeEmpty();
    }

    [Test]
    public async Task Write_MoodIntoMp3WithUserTextFrame_ReplacesTheOldValueEverywhere()
    {
        string path = _directory.Combine("song.mp3");
        await TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Mp3, _tags with { Mood = "Old Mood" });

        _writer.Write(path, MediaFileKind.Audio, new TagChanges { Mood = new TagChange<string?>("New Mood") });

        using var file = TagLib.File.Create(path);
        var tag = (TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2, false);
        TagLib.Id3v2.TextInformationFrame.Get(tag, "TMOO", false)!.Text.Should().Equal("New Mood");
        TagLib.Id3v2.UserTextInformationFrame.Get(tag, "MOOD", TagLib.StringType.UTF8, false, false)
            .Should().BeNull();
    }

    [TestCase(AudioFormat.Mp3, "mp3")]
    [TestCase(AudioFormat.Flac, "flac")]
    public async Task ReadSnapshot_FileWithMood_ReturnsTheRawMood(AudioFormat format, string extension)
    {
        string path = _directory.Combine($"song.{extension}");
        await TestMediaGenerator.CreateAudioAsync(path, format, _tags with { Mood = "Dark " });

        TagSnapshotResult result = _writer.ReadSnapshot(path);

        result.IsRead.Should().BeTrue();
        result.Snapshot!.Moods.Should().Equal("Dark ");
        result.Snapshot.Genres.Should().Equal("Alternative");
    }

    [Test]
    public void TagChanges_OnlyMood_IsNotEmpty()
    {
        new TagChanges { Mood = new TagChange<string?>(null) }.IsEmpty.Should().BeFalse();
    }

    private static FfprobeMediaProber CreateProber()
    {
        return new FfprobeMediaProber(
            Microsoft.Extensions.Options.Options.Create(new MetadataOptions { FfprobePath = FfmpegTool.FfprobePath }),
            NullLogger<FfprobeMediaProber>.Instance);
    }
}
