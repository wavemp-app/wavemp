using AwesomeAssertions;
using WaveMP.Core.Cleanup.Surveys;
using WaveMP.Core.Cleanup.Tests.Fakes;
using WaveMP.Core.Scanning.Discoveries;
using WaveMP.Core.Settings.Groups;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Cleanup.Tests.Surveys;

/// <summary>
/// Walks a media folder of the test for files the library does not use, empty folders and unfinished files of WaveMP,
/// and never touches hidden folders, the folders the scan ignores and protected folders.
/// </summary>
[TestFixture]
public class MediaFolderSurveyTests
{
    private TemporaryDirectory _media = null!;
    private MediaKindClassifier _classifier = null!;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _classifier = new MediaKindClassifier(new LibrarySettings());
    }

    [TearDown]
    public void TearDown()
    {
        _media.Dispose();
    }

    [Test]
    public void Survey_FilesOfAnAlbum_ListsOnlyTheFilesTheLibraryDoesNotUse()
    {
        _media.Write("Band/Album/01 Song.flac");
        _media.Write("Band/Album/cover.jpg");
        _media.Write("Band/Album/01 Song.lrc");
        _media.Write("Band/Album/booklet.pdf", 5);
        _media.Write("Band/Album/notes.txt", 3);
        _media.Write("Band/Album/README");
        _media.Write("Band/Album/.DS_Store");
        _media.Write("Band/Album/Thumbs.db");
        _media.Write("Band/Album/desktop.ini");

        MediaFolderFindings findings = Survey();

        findings.UnknownFiles.Select(entry => (entry.RelativePath, entry.Size)).Should().Equal(
            ("Band/Album/README", 1L),
            ("Band/Album/booklet.pdf", 5L),
            ("Band/Album/notes.txt", 3L));
        findings.EmptyFolders.Should().BeEmpty();
        findings.Leftovers.Should().BeEmpty();
    }

    [Test]
    public void Survey_EmptyFolders_ListsEveryFolderWithoutFilesTheDeepestFirst()
    {
        _media.CreateDirectory("Band/Old Album/CD1");
        _media.CreateDirectory("Band/Old Album/CD2");
        _media.CreateDirectory("Empty");
        _media.Write("Band/Album/01 Song.flac");

        MediaFolderFindings findings = Survey();

        findings.EmptyFolders.Select(entry => entry.RelativePath).Should().Equal(
            "Band/Old Album/CD1",
            "Band/Old Album/CD2",
            "Band/Old Album",
            "Empty");
        findings.EmptyFolders.Should().OnlyContain(entry => entry.Size == 0);
    }

    [Test]
    public void Survey_FolderWithHiddenOrIgnoredContent_IsNotEmpty()
    {
        _media.Write("Hidden/.DS_Store");
        _media.Write("Synology/@eaDir/thumb.jpg");
        _media.CreateDirectory("Nested/.hidden");

        MediaFolderFindings findings = Survey();

        findings.EmptyFolders.Should().BeEmpty();
        findings.UnknownFiles.Should().BeEmpty();
    }

    [Test]
    public void Survey_UnfinishedFilesOfWaveMp_ListsOnlyThoseOlderThanTheLimit()
    {
        _media.WriteOld("Band/Album/.wavemp-0123456789abcdef0123456789abcdef.tmp", 7);
        _media.WriteOld("Band/Album/.wavemp-move-0123456789abcdef0123456789abcdef.flac", 9);
        _media.Write("Band/Album/.wavemp-fedcba9876543210fedcba9876543210.tmp");
        _media.WriteOld("Band/Album/.other-tool.tmp");
        _media.Write("Band/Album/01 Song.flac");

        MediaFolderFindings findings = Survey();

        findings.Leftovers.Select(entry => (entry.RelativePath, entry.Size)).Should().Equal(
            ("Band/Album/.wavemp-0123456789abcdef0123456789abcdef.tmp", 7L),
            ("Band/Album/.wavemp-move-0123456789abcdef0123456789abcdef.flac", 9L));
        findings.UnknownFiles.Should().BeEmpty();
    }

    [Test]
    public void Survey_TrashAndProtectedFolders_AreNeverEnteredAndKeepTheirParent()
    {
        _media.Write(".wavemp-trash/20261216T101500Z-3f2a9c1b/Band/booklet.pdf");
        _media.WriteOld(".wavemp-trash/20261216T101500Z-3f2a9c1b/Band/.wavemp-old.tmp");
        string import = _media.CreateDirectory("Inbox/import");
        _media.Write("Inbox/import/new.pdf");
        _media.CreateDirectory("Inbox/import/Empty");
        _media.CreateDirectory("Other source/Empty");

        MediaFolderFindings findings = Survey(import, _media.Combine("Other source"));

        findings.UnknownFiles.Should().BeEmpty();
        findings.Leftovers.Should().BeEmpty();
        findings.EmptyFolders.Should().BeEmpty();
    }

    [Test]
    public void Survey_EmptyMediaFolder_NeverListsTheMediaFolderItself()
    {
        Survey().EmptyFolders.Should().BeEmpty();
    }

    [Test]
    public void IsProtected_PathInsideOrEqualOrBeside_TellsThemApart()
    {
        string import = _media.Combine("import");

        MediaFolderSurvey.IsProtected(_media.Combine("import"), [import]).Should().BeTrue();
        MediaFolderSurvey.IsProtected(_media.Combine("import/Band/x.pdf"), [import]).Should().BeTrue();
        MediaFolderSurvey.IsProtected(_media.Combine("imports/x.pdf"), [import]).Should().BeFalse();
    }

    private MediaFolderFindings Survey(params string[] protectedPaths)
    {
        return MediaFolderSurvey.Survey(
            _media.Path,
            _classifier,
            protectedPaths,
            DateTimeOffset.UtcNow.AddHours(-1),
            CancellationToken.None);
    }
}
