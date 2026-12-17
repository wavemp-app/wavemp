using AwesomeAssertions;
using WaveMP.Core.Imports.Pipelines;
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
        MediaFileMetadata metadata = new() { Codec = "aac", IsProtected = true };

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
}
