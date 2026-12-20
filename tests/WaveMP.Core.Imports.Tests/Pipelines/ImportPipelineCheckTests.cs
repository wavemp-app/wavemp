using AwesomeAssertions;
using WaveMP.Core.Imports.Pipelines;
using WaveMP.Core.Metadata.Probes;
using WaveMP.Core.Metadata.Readers;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Imports.Tests.Pipelines;

[TestFixture]
public class ImportPipelineCheckTests
{
    [Test]
    public void Check_ReadableAudio_TakesIt()
    {
        ImportPipeline.Check(new MediaFileMetadata { Codec = "flac" }, MediaFileKind.Audio).Should().BeNull();
    }

    [Test]
    public void Check_ProtectedFile_RejectsItAsProtected()
    {
        MediaFileMetadata metadata = new() { Codec = "aac", Issue = MediaFileIssue.Protected };

        ImportPipeline.Check(metadata, MediaFileKind.Audio).Should().Be(ImportErrorCode.Protected);
    }

    [TestCase(MediaFileIssue.Unreadable)]
    [TestCase(MediaFileIssue.ProbeFailed)]
    public void Check_FileFfprobeCannotRead_RejectsItAsUnreadable(MediaFileIssue issue)
    {
        MediaFileMetadata metadata = new() { Issue = issue };

        ImportPipeline.Check(metadata, MediaFileKind.Audio).Should().Be(ImportErrorCode.Unreadable);
    }

    [Test]
    public void Check_UnreadableTagsOnly_TakesIt()
    {
        MediaFileMetadata metadata = new() { Codec = "mp3", Issue = MediaFileIssue.TagsUnreadable };

        ImportPipeline.Check(metadata, MediaFileKind.Audio).Should().BeNull();
    }

    [Test]
    public void Check_AudioFileWithoutAudio_RejectsItAsUnsupported()
    {
        ImportPipeline.Check(new MediaFileMetadata(), MediaFileKind.Audio)
            .Should().Be(ImportErrorCode.UnsupportedFormat);
    }

    [Test]
    public void Check_VideoFileWithSoundOnly_TakesIt()
    {
        ImportPipeline.Check(new MediaFileMetadata { AudioCodec = "aac" }, MediaFileKind.Video).Should().BeNull();
    }

    [TestCase(MediaFileKind.Audio)]
    [TestCase(MediaFileKind.Video)]
    public void CheckDecoded_DecodedSound_TakesIt(MediaFileKind kind)
    {
        ImportPipeline.CheckDecoded(new DecodedFrames(Audio: 3, Video: 0), kind).Should().BeNull();
    }

    [Test]
    public void CheckDecoded_VideoWithDecodedPicturesOnly_TakesIt()
    {
        ImportPipeline.CheckDecoded(new DecodedFrames(Audio: 0, Video: 5), MediaFileKind.Video).Should().BeNull();
    }

    [Test]
    public void CheckDecoded_AudioFileWithDecodedPicturesOnly_RejectsItAsUnreadable()
    {
        ImportPipeline.CheckDecoded(new DecodedFrames(Audio: 0, Video: 5), MediaFileKind.Audio)
            .Should().Be(ImportErrorCode.Unreadable);
    }

    [TestCase(MediaFileKind.Audio)]
    [TestCase(MediaFileKind.Video)]
    public void CheckDecoded_NothingDecoded_RejectsItAsUnreadable(MediaFileKind kind)
    {
        ImportPipeline.CheckDecoded(new DecodedFrames(Audio: 0, Video: 0), kind)
            .Should().Be(ImportErrorCode.Unreadable);
    }

    [Test]
    public void CheckDecoded_FfprobeFailedToDecode_RejectsItAsUnreadable()
    {
        ImportPipeline.CheckDecoded(null, MediaFileKind.Audio).Should().Be(ImportErrorCode.Unreadable);
    }
}
