using AwesomeAssertions;
using WaveMP.Core.Library.Checks;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Library.Tests.Checks;

[TestFixture]
public class LibraryIssueTypesTests
{
    [TestCase(LibraryIssueType.MissingTags, new[] { LibraryIssueFix.EditMetadata, LibraryIssueFix.SearchOnline })]
    [TestCase(LibraryIssueType.UnknownAlbum, new[] { LibraryIssueFix.EditMetadata, LibraryIssueFix.SearchOnline })]
    [TestCase(LibraryIssueType.MissingCover, new[] { LibraryIssueFix.EditMetadata, LibraryIssueFix.SearchOnline })]
    [TestCase(LibraryIssueType.PossibleDuplicate, new[] { LibraryIssueFix.EditMetadata })]
    [TestCase(
        LibraryIssueType.PossibleMultipleArtists,
        new[] { LibraryIssueFix.EditMetadata, LibraryIssueFix.SplitArtists })]
    [TestCase(LibraryIssueType.VideoWithoutAudio, new LibraryIssueFix[0])]
    [TestCase(LibraryIssueType.AudioWithoutVideo, new LibraryIssueFix[0])]
    [TestCase(LibraryIssueType.UnreadableFile, new LibraryIssueFix[0])]
    public void FixesOf_TrackWithAudio_OffersTheFixesOfTheKindAndTheFiles(
        LibraryIssueType type,
        LibraryIssueFix[] fixes)
    {
        LibraryIssueTypes.FixesOf(type, hasTrack: true, hasAudio: true, hasSuggestedArtists: true)
            .Should().Equal([.. fixes, LibraryIssueFix.ShowFiles]);
    }

    [Test]
    public void FixesOf_TrackWithoutAudio_OffersOnlyTheFiles()
    {
        LibraryIssueTypes.FixesOf(LibraryIssueType.MissingTags, hasTrack: true, hasAudio: false)
            .Should().Equal(LibraryIssueFix.ShowFiles);
    }

    [Test]
    public void FixesOf_SeveralArtistsWithoutSuggestion_OffersNoSplit()
    {
        LibraryIssueTypes.FixesOf(LibraryIssueType.PossibleMultipleArtists, hasTrack: true, hasAudio: true)
            .Should().Equal(LibraryIssueFix.EditMetadata, LibraryIssueFix.ShowFiles);
    }

    [Test]
    public void FixesOf_ProblemWithoutTrack_OffersNothing()
    {
        LibraryIssueTypes.FixesOf(LibraryIssueType.UnreadableFile, hasTrack: false, hasAudio: false)
            .Should().BeEmpty();
    }
}
