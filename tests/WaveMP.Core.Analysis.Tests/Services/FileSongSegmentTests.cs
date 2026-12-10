using AwesomeAssertions;
using WaveMP.Core.Analysis.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Segments;

namespace WaveMP.Core.Analysis.Tests.Services;

[TestFixture]
public class FileSongSegmentTests
{
    private static readonly SongSegment _found = new(
        [new SongPiece(5_000, 0, 200_000)],
        SongSegmentMethod.Alignment,
        0.9,
        false,
        false);

    [Test]
    public void State_FoundWithConfidence_IsSure()
    {
        Segment(_found).State.Should().Be(SongSegmentState.Sure);
    }

    [Test]
    public void State_FoundWithLowConfidence_IsUnsure()
    {
        Segment(_found with { Confidence = 0.3 }).State.Should().Be(SongSegmentState.Unsure);
    }

    [Test]
    public void State_NothingFound_IsWholeFile()
    {
        Segment(SongSegment.WholeFile).State.Should().Be(SongSegmentState.WholeFile);
    }

    [Test]
    public void State_Mismatch_IsMismatchBeforeTheConfidence()
    {
        Segment(_found with { Mismatch = true }).State.Should().Be(SongSegmentState.Mismatch);
    }

    [TestCase(SongAnalysisStatus.NoSound, SongSegmentState.NoSound)]
    [TestCase(SongAnalysisStatus.Failed, SongSegmentState.Failed)]
    public void State_SoundNotAnalyzed_NamesWhy(SongAnalysisStatus status, SongSegmentState state)
    {
        Segment(SongSegment.WholeFile, status).State.Should().Be(state);
    }

    [Test]
    public void State_WaitingForAnalysis_IsPendingBeforeEverythingButACorrection()
    {
        Segment(_found with { Mismatch = true }, SongAnalysisStatus.Failed, pending: true).State
            .Should().Be(SongSegmentState.Pending);
    }

    [Test]
    public void State_CorrectedByTheAdmin_IsCorrectedEvenWhileWaiting()
    {
        Segment(_found with { Manual = true }, pending: true).State.Should().Be(SongSegmentState.Corrected);
    }

    private static FileSongSegment Segment(
        SongSegment effective,
        SongAnalysisStatus status = SongAnalysisStatus.Analyzed,
        bool pending = false)
    {
        MediaFileAnalysis analysis = new()
        {
            MediaFileId = Guid.Empty,
            Version = 1,
            FileSize = 1000,
            FileModifiedAt = DateTimeOffset.UnixEpoch,
            AnalyzedAt = DateTimeOffset.UnixEpoch,
            Status = status,
            Method = effective.Method,
            Confidence = effective.Confidence,
            Pieces = [.. effective.Pieces],
        };
        return new FileSongSegment(
            MediaFileKind.Audio,
            Guid.NewGuid(),
            TimeSpan.FromSeconds(210),
            analysis,
            pending,
            effective,
            null,
            null,
            effective);
    }
}
