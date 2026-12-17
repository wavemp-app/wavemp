using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Lyrics.Documents;
using WaveMP.Core.Lyrics.Files;
using WaveMP.Core.Lyrics.Options;
using WaveMP.Core.Lyrics.Saving;
using WaveMP.Core.Lyrics.Tests.Fakes;
using WaveMP.Core.Lyrics.Versions;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Lyrics.Tests.Versions;

/// <summary>
/// The earlier lyrics files of a song, with a media folder and a data folder of the test: the real file store keeps
/// every replaced file as a checked copy, and a restore puts one back byte for byte after keeping the current file.
/// </summary>
[TestFixture]
public class LyricsVersionsTests
{
    private static readonly Guid _trackId = Guid.NewGuid();
    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private TemporaryDirectory _media = null!;
    private TemporaryDirectory _data = null!;
    private FakeReplacedLyricsFileRepository _replaced = null!;
    private ILyricsRepository _tracks = null!;
    private ILibraryScanner _scanner = null!;
    private LyricsOptions _options = null!;
    private LyricsFileArchive _archive = null!;
    private LyricsFileStore _store = null!;
    private LyricsSaver _saver = null!;
    private LyricsVersions _versions = null!;
    private string? _lyricsFile;
    private LyricsDownloadRow? _download;
    private bool _writable;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _data = new TemporaryDirectory();
        _media.CreateDirectory("Band");
        _replaced = new FakeReplacedLyricsFileRepository();
        _lyricsFile = "Band/Song.lrc";
        _download = null;
        _writable = true;
        _tracks = Substitute.For<ILyricsRepository>();
        _tracks.FindTrackAsync(_trackId, Arg.Any<CancellationToken>())
            .Returns(_ => Row(_lyricsFile) with { Download = _download });
        _tracks.SaveDownloadAsync(Arg.Any<LyricsDownload>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                LyricsDownload saved = call.Arg<LyricsDownload>();
                _download = new LyricsDownloadRow(saved.Status, saved.Content, saved.CheckedAt, saved.OtherVersion);
                return true;
            });
        _scanner = Substitute.For<ILibraryScanner>();
        _options = new LyricsOptions { RootPath = _data.Combine("lyrics") };
        IMediaFileLocator locator = Substitute.For<IMediaFileLocator>();
        locator.TryGetFullPath(MediaSource.DefaultId, Arg.Any<string>(), out Arg.Any<string>())
            .Returns(call =>
            {
                // Without _writable the folder of the song is missing, so no lyrics file can be created there.
                call[2] = _media.Combine((_writable ? "" : "read-only/") + call.ArgAt<string>(1));
                return true;
            });
        _archive = new LyricsFileArchive(
            _replaced,
            Microsoft.Extensions.Options.Options.Create(_options),
            TimeProvider.System,
            NullLogger<LyricsFileArchive>.Instance);
        _store = new LyricsFileStore(
            locator,
            _archive,
            new FolderTrash(_media.Path),
            Microsoft.Extensions.Options.Options.Create(_options),
            TimeProvider.System,
            NullLogger<LyricsFileStore>.Instance);
        _saver = new LyricsSaver(
            _tracks,
            _store,
            _archive,
            _scanner,
            TimeProvider.System,
            NullLogger<LyricsSaver>.Instance);
        _versions = new LyricsVersions(_tracks, _replaced, _archive, _store, _saver);
    }

    [TearDown]
    public void TearDown()
    {
        _media.Dispose();
        _data.Dispose();
    }

    [Test]
    public async Task ListAsync_UnknownTrack_ReturnsNull()
    {
        (await _versions.ListAsync(Guid.NewGuid())).Should().BeNull();
    }

    [Test]
    public async Task ListAsync_NothingReplaced_ReturnsAnEmptyList()
    {
        await File.WriteAllTextAsync(_media.Combine("Band/Song.lrc"), "Own");

        (await _versions.ListAsync(_trackId)).Should().BeEmpty();
    }

    [Test]
    public async Task ListAsync_AfterReplacements_ListsTheEarlierFilesLatestFirstWithTheirFirstLines()
    {
        await File.WriteAllTextAsync(
            _media.Combine("Band/Song.lrc"),
            "[ar:Band]\n[00:01.00]First line\n[00:02.00]\n[00:03.00]Second line\n[00:04.00]Third\n[00:05.00]Fourth");
        await ReplaceAsync("Plain words\nof an upload");
        await ReplaceAsync("Newest");

        IReadOnlyList<LyricsVersion> versions = (await _versions.ListAsync(_trackId))!;

        versions.Should().HaveCount(2);
        versions[0].Should().BeEquivalentTo(new
        {
            FileName = "Song.lrc",
            IsCurrent = false,
            Type = LyricsType.Static,
            LineCount = 2,
            Preview = new[] { "Plain words", "of an upload" },
        });
        versions[1].Should().BeEquivalentTo(new
        {
            IsCurrent = false,
            Type = LyricsType.LineSynchronized,
            LineCount = 4,
            Preview = new[] { "First line", "Second line", "Third" },
        });
        versions[1].ReplacedAt.Should().BeOnOrBefore(versions[0].ReplacedAt);
    }

    [Test]
    public async Task ListAsync_OnlyFilesInThePlaceOfTheSongWhoseCopiesAreThere()
    {
        await File.WriteAllTextAsync(_media.Combine("Band/Other.lrc"), "Other song");
        await File.WriteAllTextAsync(_media.Combine("Band/Song.lrc"), "Own");
        await File.WriteAllTextAsync(_media.Combine("Song.lrc"), "Song of another folder");
        await File.WriteAllTextAsync(_media.Combine("Band/Song.txt"), "Not lyrics");
        await _store.ReplaceAsync(MediaSource.DefaultId, "Band/Other.lrc", _utf8.GetBytes("x"));
        await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", _utf8.GetBytes("x"));
        await _store.ReplaceAsync(MediaSource.DefaultId, "Band/Song.txt", _utf8.GetBytes("x"));
        await ReplaceAsync("Second");
        await ReplaceAsync("Third");
        ReplacedLyricsFile gone = _replaced.Files.Last(file => file.FileName == "Song.lrc"
            && file.DirectoryPath == "Band");
        File.Delete(VerifiedCopies.PathOf(_options.ReplacedPath, gone.CopyPath)!);

        IReadOnlyList<LyricsVersion> versions = (await _versions.ListAsync(_trackId))!;

        versions.Should().ContainSingle().Which.Preview.Should().Equal("Own");
        _replaced.Files.Should().HaveCount(5);
    }

    [Test]
    public async Task RestoreAsync_EarlierFile_PutsItBackByteForByteAfterKeepingTheCurrentFile()
    {
        byte[] own = Encoding.Latin1.GetBytes("[00:01.00]Eigene Zeilen\n[00:02.00]Grüße");
        await File.WriteAllBytesAsync(_media.Combine("Band/Song.lrc"), own);
        await ReplaceAsync("Uploaded");
        Guid ownVersion = _replaced.Files.Single().Id;

        LyricsVersionRestoreStatus status = await _versions.RestoreAsync(_trackId, ownVersion);

        status.Should().Be(LyricsVersionRestoreStatus.Restored);
        (await File.ReadAllBytesAsync(_media.Combine("Band/Song.lrc"))).Should().Equal(own);
        _replaced.Files.Should().HaveCount(2);
        (await _archive.ReadAsync(_replaced.Files[0])).Should().Equal(own);
        (await _archive.ReadAsync(_replaced.Files[1])).Should().Equal(_utf8.GetBytes("Uploaded"));
        Directory.GetFiles(_media.Combine("Band")).Should().ContainSingle();
        await _tracks.Received().SaveDownloadAsync(
            Arg.Is<LyricsDownload>(download => download.Status == LyricsDownloadStatus.Uploaded
                && download.Content == null
                && !download.OtherVersion),
            Arg.Any<CancellationToken>());
        await _scanner.Received().RefreshFolderAsync(
            MediaSource.DefaultId,
            "Band",
            Arg.Is<IReadOnlyCollection<string>>(paths => paths.Contains("Band/Song.lrc")),
            Arg.Any<CancellationToken>());

        IReadOnlyList<LyricsVersion> versions = (await _versions.ListAsync(_trackId))!;
        versions.Select(version => (version.Id, version.IsCurrent)).Should().Equal(
            (_replaced.Files[1].Id, false),
            (ownVersion, true));
    }

    [Test]
    public async Task RestoreAsync_Twice_KeepsNoSecondCopyOfTheSameFile()
    {
        await File.WriteAllTextAsync(_media.Combine("Band/Song.lrc"), "Own");
        await ReplaceAsync("Uploaded");
        Guid ownVersion = _replaced.Files.Single().Id;

        (await _versions.RestoreAsync(_trackId, ownVersion)).Should().Be(LyricsVersionRestoreStatus.Restored);
        (await _versions.RestoreAsync(_trackId, ownVersion)).Should().Be(LyricsVersionRestoreStatus.Restored);

        _replaced.Files.Should().HaveCount(2);
        (await File.ReadAllTextAsync(_media.Combine("Band/Song.lrc"))).Should().Be("Own");
    }

    [Test]
    public async Task RestoreAsync_LyricsFileRemovedSinceThen_CreatesItAgain()
    {
        await File.WriteAllTextAsync(_media.Combine("Band/Song.lrc"), "Own");
        await ReplaceAsync("Uploaded");
        File.Delete(_media.Combine("Band/Song.lrc"));
        _lyricsFile = null;

        (await _versions.RestoreAsync(_trackId, _replaced.Files.Single().Id))
            .Should().Be(LyricsVersionRestoreStatus.Restored);

        (await File.ReadAllTextAsync(_media.Combine("Band/Song.lrc"))).Should().Be("Own");
        _replaced.Files.Should().ContainSingle();
    }

    [Test]
    public async Task RestoreAsync_UnknownTrackOrVersionOfAnotherSong_ChangesNothing()
    {
        await File.WriteAllTextAsync(_media.Combine("Band/Other.lrc"), "Other song");
        await _store.ReplaceAsync(MediaSource.DefaultId, "Band/Other.lrc", _utf8.GetBytes("x"));
        await File.WriteAllTextAsync(_media.Combine("Band/Song.lrc"), "Own");
        Guid other = _replaced.Files.Single().Id;

        (await _versions.RestoreAsync(Guid.NewGuid(), other)).Should().Be(LyricsVersionRestoreStatus.TrackNotFound);
        (await _versions.RestoreAsync(_trackId, other)).Should().Be(LyricsVersionRestoreStatus.VersionNotFound);
        (await _versions.RestoreAsync(_trackId, Guid.NewGuid()))
            .Should().Be(LyricsVersionRestoreStatus.VersionNotFound);

        (await File.ReadAllTextAsync(_media.Combine("Band/Song.lrc"))).Should().Be("Own");
        _replaced.Files.Should().ContainSingle();
    }

    [Test]
    public async Task RestoreAsync_DamagedCopy_IsRefusedAndChangesNothing()
    {
        await File.WriteAllTextAsync(_media.Combine("Band/Song.lrc"), "Own");
        await ReplaceAsync("Uploaded");
        ReplacedLyricsFile kept = _replaced.Files.Single();
        await File.WriteAllTextAsync(VerifiedCopies.PathOf(_options.ReplacedPath, kept.CopyPath)!, "Owm");

        (await _versions.RestoreAsync(_trackId, kept.Id)).Should().Be(LyricsVersionRestoreStatus.VersionDamaged);

        (await File.ReadAllTextAsync(_media.Combine("Band/Song.lrc"))).Should().Be("Uploaded");
        _replaced.Files.Should().ContainSingle();
    }

    [Test]
    public async Task RestoreAsync_CurrentFileCannotBeKept_ChangesNothing()
    {
        await File.WriteAllTextAsync(_media.Combine("Band/Song.lrc"), "Own");
        await ReplaceAsync("Uploaded");
        _replaced.Fails = true;

        (await _versions.RestoreAsync(_trackId, _replaced.Files.Single().Id))
            .Should().Be(LyricsVersionRestoreStatus.BackupFailed);

        (await File.ReadAllTextAsync(_media.Combine("Band/Song.lrc"))).Should().Be("Uploaded");
        Directory.GetFiles(_media.Combine("Band")).Should().ContainSingle();
        Directory.GetDirectories(_options.ReplacedPath).Should().ContainSingle();
    }

    [Test]
    public async Task ListAsync_LyricsOfTheDatabaseReplaced_ListsThemWithTheirOrigin()
    {
        UseLyricsOfTheDatabase("[00:01.00]Typed by hand\n[00:02.00]Grüße");

        (await SaveAsync("New lyrics")).Should().Be(LyricsSaveOutcome.SavedToDatabase);

        _download!.Content.Should().Be("New lyrics");
        ReplacedLyricsFile kept = _replaced.Files.Single();
        kept.Should().BeEquivalentTo(new
        {
            SourceId = MediaSource.DefaultId,
            DirectoryPath = "Band",
            FileName = "Song.lrc",
            Origin = ReplacedLyricsOrigin.Database,
        });
        (await _archive.ReadAsync(kept)).Should().Equal(_utf8.GetBytes("[00:01.00]Typed by hand\n[00:02.00]Grüße"));
        IReadOnlyList<LyricsVersion> versions = (await _versions.ListAsync(_trackId))!;
        versions.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            kept.Id,
            FileName = "Song.lrc",
            Origin = ReplacedLyricsOrigin.Database,
            Size = _utf8.GetByteCount("[00:01.00]Typed by hand\n[00:02.00]Grüße"),
            IsCurrent = false,
            Type = LyricsType.LineSynchronized,
            LineCount = 2,
            Preview = new[] { "Typed by hand", "Grüße" },
        });
    }

    [Test]
    public async Task SaveAsync_SameLyricsAsInTheDatabase_KeepsNoCopy()
    {
        UseLyricsOfTheDatabase("Typed by hand");

        (await SaveAsync("Typed by hand")).Should().Be(LyricsSaveOutcome.SavedToDatabase);

        _replaced.Files.Should().BeEmpty();
        Directory.Exists(_options.ReplacedPath).Should().BeFalse();
    }

    [Test]
    public async Task SaveAsync_LyricsOfTheDatabaseCannotBeKept_ChangesNothing()
    {
        UseLyricsOfTheDatabase("Typed by hand");
        _replaced.Fails = true;

        (await SaveAsync("New lyrics")).Should().Be(LyricsSaveOutcome.BackupFailed);

        _download!.Content.Should().Be("Typed by hand");
        await _tracks.DidNotReceiveWithAnyArgs().SaveDownloadAsync(default!, default);
        Directory.GetDirectories(_options.ReplacedPath).Should().BeEmpty();
    }

    [Test]
    public async Task RestoreAsync_LyricsOfTheDatabase_PutsThemBackAfterKeepingTheCurrentOnes()
    {
        UseLyricsOfTheDatabase("Typed by hand");
        await SaveAsync("New lyrics");
        Guid typed = _replaced.Files.Single().Id;

        (await _versions.RestoreAsync(_trackId, typed)).Should().Be(LyricsVersionRestoreStatus.Restored);

        _download.Should().BeEquivalentTo(new { Status = LyricsDownloadStatus.Uploaded, Content = "Typed by hand" });
        _replaced.Files.Should().HaveCount(2);
        _replaced.Files[1].Origin.Should().Be(ReplacedLyricsOrigin.Database);
        (await _archive.ReadAsync(_replaced.Files[1])).Should().Equal(_utf8.GetBytes("New lyrics"));
        IReadOnlyList<LyricsVersion> versions = (await _versions.ListAsync(_trackId))!;
        versions.Select(version => (version.Id, version.IsCurrent)).Should().Equal(
            (_replaced.Files[1].Id, false),
            (typed, true));
    }

    [Test]
    public async Task RestoreAsync_LyricsOfTheDatabaseOnceTheFolderIsWritable_CreatesTheLyricsFile()
    {
        UseLyricsOfTheDatabase("Typed by hand");
        await SaveAsync("New lyrics");
        Guid typed = _replaced.Files.Single().Id;
        _writable = true;

        (await _versions.RestoreAsync(_trackId, typed)).Should().Be(LyricsVersionRestoreStatus.Restored);

        (await File.ReadAllTextAsync(_media.Combine("Band/Song.lrc"))).Should().Be("Typed by hand");
        _download.Should().BeEquivalentTo(new { Status = LyricsDownloadStatus.Uploaded, Content = (string?)null });
        _replaced.Files.Should().HaveCount(2);
        (await _archive.ReadAsync(_replaced.Files[1])).Should().Equal(_utf8.GetBytes("New lyrics"));
    }

    /// <summary>
    /// A song whose folder cannot be written, with lyrics an admin uploaded into the database.
    /// </summary>
    private void UseLyricsOfTheDatabase(string content)
    {
        _writable = false;
        _lyricsFile = null;
        _download = new LyricsDownloadRow(LyricsDownloadStatus.Uploaded, content, DateTimeOffset.UnixEpoch);
    }

    private async Task<LyricsSaveOutcome> SaveAsync(string text)
    {
        LyricsTrackRow track = (await _tracks.FindTrackAsync(_trackId))!;
        return await _saver.SaveAsync(
            track,
            text,
            LyricsOrigin.Upload,
            otherVersion: false,
            replace: true,
            CancellationToken.None);
    }

    private async Task ReplaceAsync(string text)
    {
        (await _store.ReplaceAsync(MediaSource.DefaultId, "Band/Song.lrc", _utf8.GetBytes(text)))
            .Should().Be(LyricsFileWriteStatus.Created);
    }

    private static LyricsTrackRow Row(string? lyricsFile)
    {
        return new LyricsTrackRow(
            _trackId,
            MediaSource.DefaultId,
            "Band",
            "Song",
            "Song",
            "Band",
            "Album",
            TimeSpan.FromSeconds(180),
            lyricsFile,
            "Band/Song.mp3",
            null,
            null);
    }
}
