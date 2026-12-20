using AwesomeAssertions;
using WaveMP.Core.Metadata.Probes;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Metadata.Tests.Probes;

[TestFixture]
public class DecodedFramesTests
{
    [TestCase(MediaFileKind.Audio, 3, 0, true)]
    [TestCase(MediaFileKind.Audio, 0, 5, false)]
    [TestCase(MediaFileKind.Audio, 0, 0, false)]
    [TestCase(MediaFileKind.Video, 0, 5, true)]
    [TestCase(MediaFileKind.Video, 3, 0, true)]
    [TestCase(MediaFileKind.Video, 0, 0, false)]
    public void IsDecoded_Frames_TellWhetherSomethingCanBePlayed(
        MediaFileKind kind,
        int audio,
        int video,
        bool decoded)
    {
        DecodedFrames.IsDecoded(new DecodedFrames(audio, video), kind).Should().Be(decoded);
    }

    [TestCase(MediaFileKind.Audio)]
    [TestCase(MediaFileKind.Video)]
    public void IsDecoded_NothingDecoded_IsFalse(MediaFileKind kind)
    {
        DecodedFrames.IsDecoded(null, kind).Should().BeFalse();
    }
}
