using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WaveMP.Core.Lyrics.Files;
using WaveMP.Core.Lyrics.Options;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Lyrics.Tests.Files;

/// <summary>
/// Lyrics files in a media folder of the test; replaced files are kept in a data folder of the test. Every test checks
/// that no lyrics are lost: the old file is either still in place or kept byte for byte as a recorded copy.
/// </summary>
[TestFixture]
public class LyricsFileStoreTests
{
    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private TemporaryDirectory _media = null!;
    private TemporaryDirectory _data = null!;
    private List<ReplacedLyricsFile> _recorded = null!;
    private IReplacedLyricsFileRepository _repository = null!;
    private LyricsOptions _options = null!;
    private LyricsFileArchive _archive = null!;
    private FolderTrash _trash = null!;
    private LyricsFileStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _data = new TemporaryDirectory();
        _recorded = [];
        _repository = Substitute.For<IReplacedLyricsFileRepository>();
        _repository.AddAsync(Arg.Any<ReplacedLyricsFile>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _recorded.Add(call.Arg<ReplacedLyricsFile>());
                return Task.CompletedTask;
            });
        _options = new LyricsOptions { MaxFileBytes = 100, RootPath = _data.Combine("lyrics") };
        _archive = new LyricsFileArchive(
            _repository,
            Microsoft.Extensions.Options.Options.Create(_options),
            TimeProvider.System,
            NullLogger<LyricsFileArchive>.Instance);
        _trash = new FolderTrash(_media.Path);
        _store = CreateStore(_archive);
    }

    [TearDown]
    public void TearDown()
    {
        _media.Dispose();
        _data.Dispose();
    }

    [Test]
    public async Task ReadAsync_ExistingFile_ReturnsItsText()
    {
        await File.WriteAllTextAsync(_media.Combine("Song.lrc"), "[00:01.00]Hello", new UTF8Encoding(true));

        string? text = await _store.ReadAsync(MediaSource.DefaultId, "Song.lrc");

        text.Should().Be("[00:01.00]Hello");
    }

    [Test]
    public async Task ReadAsync_MissingTooLargeOrOutsideFile_ReturnsNull()
    {
        await File.WriteAllTextAsync(_media.Combine("Large.lrc"), new string('x', 101));

        (await _store.ReadAsync(MediaSource.DefaultId, "Missing.lrc")).Should().BeNull();
        (await _store.ReadAsync(MediaSource.DefaultId, "Large.lrc")).Should().BeNull();
        (await _store.ReadAsync(MediaSource.DefaultId, "../Other.lrc")).Should().BeNull();
        (await _store.ReadContentAsync(MediaSource.DefaultId, "Large.lrc")).Should().BeNull();
    }

    [Test]
    public async Task ReadContentAsync_ExistingFile_ReturnsItsBytes()
    {
        byte[] latin1 = Encoding.Latin1.GetBytes("Grüße");
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), latin1);

        (await _store.ReadContentAsync(MediaSource.DefaultId, "Song.lrc")).Should().Equal(latin1);
    }

    [Test]
    public async Task CreateAsync_NewFile_WritesTheBytesWithoutATemporaryFile()
    {
        LyricsFileWriteStatus status =
            await _store.CreateAsync(MediaSource.DefaultId, "Song.lrc", Utf8("[00:01.00]Grüße"));

        status.Should().Be(LyricsFileWriteStatus.Created);
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(Utf8("[00:01.00]Grüße"));
        Directory.GetFiles(_media.Path).Should().ContainSingle();
        _recorded.Should().BeEmpty();
    }

    [Test]
    public async Task CreateAsync_ExistingFile_KeepsItAndKeepsNoCopy()
    {
        await File.WriteAllTextAsync(_media.Combine("Song.lrc"), "Own lyrics");

        LyricsFileWriteStatus status = await _store.CreateAsync(MediaSource.DefaultId, "Song.lrc", Utf8("Downloaded"));

        status.Should().Be(LyricsFileWriteStatus.Exists);
        (await File.ReadAllTextAsync(_media.Combine("Song.lrc"))).Should().Be("Own lyrics");
        Directory.GetFiles(_media.Path).Should().ContainSingle();
        _recorded.Should().BeEmpty();
        Directory.Exists(_options.ReplacedPath).Should().BeFalse();
    }

    [Test]
    public async Task CreateAsync_MissingFolderOrPathOutsideTheMediaFolder_IsNotWritable()
    {
        (await _store.CreateAsync(MediaSource.DefaultId, "Gone/Song.lrc", Utf8("Lyrics"))).Should().Be(
            LyricsFileWriteStatus.NotWritable);
        (await _store.CreateAsync(MediaSource.DefaultId, "../Song.lrc", Utf8("Lyrics"))).Should().Be(
            LyricsFileWriteStatus.NotWritable);
    }

    [Test]
    public async Task ReplaceAsync_ExistingFile_KeepsACheckedCopyFirstAndReplacesIt()
    {
        _media.CreateDirectory("Band");
        byte[] own = Encoding.Latin1.GetBytes("[00:01.00]Meine eigenen Zeilen, Grüße");
        await File.WriteAllBytesAsync(_media.Combine("Band/Song.lrc"), own);

        LyricsFileWriteStatus status = await _store.ReplaceAsync(MediaSource.DefaultId, "Band/Song.lrc", Utf8("New"));

        status.Should().Be(LyricsFileWriteStatus.Created);
        (await File.ReadAllBytesAsync(_media.Combine("Band/Song.lrc"))).Should().Equal(Utf8("New"));
        Directory.GetFiles(_media.Combine("Band")).Should().ContainSingle();
        ReplacedLyricsFile kept = _recorded.Should().ContainSingle().Subject;
        kept.SourceId.Should().Be(MediaSource.DefaultId);
        kept.DirectoryPath.Should().Be("Band");
        kept.FileName.Should().Be("Song.lrc");
        kept.Size.Should().Be(own.Length);
        kept.Sha256.Should().Be(VerifiedCopies.HashOf(own));
        (await _archive.ReadAsync(kept)).Should().Equal(own);
        TrashedFile trashed = _trash.Files.Should().ContainSingle().Subject;
        (trashed.OriginalPath, trashed.Reason).Should().Be(("Band/Song.lrc", TrashReason.Replaced));
        (await File.ReadAllBytesAsync(_trash.FullPathOf(trashed))).Should().Equal(own);
    }

    [Test]
    public async Task ReplaceAsync_TrashFails_ReplacesNothing()
    {
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), Utf8("Own"));
        _trash.FailWith = TrashMoveStatus.Failed;

        LyricsFileWriteStatus status = await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("New"));

        status.Should().Be(LyricsFileWriteStatus.NotWritable);
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(Utf8("Own"));
        Directory.GetFiles(_media.Path).Should().ContainSingle();
    }

    [Test]
    public async Task ReplaceAsync_SameContent_ChangesNothingAndKeepsNoCopy()
    {
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), Utf8("Same"));

        (await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("Same")))
            .Should().Be(LyricsFileWriteStatus.Created);

        _recorded.Should().BeEmpty();
        _trash.Files.Should().BeEmpty();
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(Utf8("Same"));
    }

    [Test]
    public async Task ReplaceAsync_NoFileYet_CreatesItAndKeepsNoCopy()
    {
        (await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("First")))
            .Should().Be(LyricsFileWriteStatus.Created);

        _recorded.Should().BeEmpty();
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(Utf8("First"));
    }

    [Test]
    public async Task ReplaceAsync_Repeatedly_KeepsEveryEarlierFile()
    {
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), Utf8("One"));

        await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("Two"));
        await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("Three"));
        await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("Three"));

        _recorded.Should().HaveCount(2);
        _recorded.Select(file => file.CopyPath).Should().OnlyHaveUniqueItems();
        (await _archive.ReadAsync(_recorded[0])).Should().Equal(Utf8("One"));
        (await _archive.ReadAsync(_recorded[1])).Should().Equal(Utf8("Two"));
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(Utf8("Three"));
    }

    [Test]
    public async Task ReplaceAsync_DataFolderNotWritable_ReplacesNothing()
    {
        // A file where the folder of the copies would be: no folder can be created there.
        Directory.CreateDirectory(_options.RootPath);
        await File.WriteAllTextAsync(_options.ReplacedPath, "in the way");
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), Utf8("Own"));

        LyricsFileWriteStatus status = await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("New"));

        status.Should().Be(LyricsFileWriteStatus.BackupFailed);
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(Utf8("Own"));
        Directory.GetFiles(_media.Path).Should().ContainSingle();
        _recorded.Should().BeEmpty();
    }

    [Test]
    public async Task ReplaceAsync_CopyCannotBeRecorded_ReplacesNothingAndRemovesTheUnrecordedCopy()
    {
        _repository.AddAsync(Arg.Any<ReplacedLyricsFile>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The database is gone."));
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), Utf8("Own"));

        LyricsFileWriteStatus status = await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("New"));

        status.Should().Be(LyricsFileWriteStatus.BackupFailed);
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(Utf8("Own"));
        Directory.GetFiles(_media.Path).Should().ContainSingle();
        Directory.GetFileSystemEntries(_options.ReplacedPath).Should().BeEmpty();
    }

    [Test]
    public async Task ReplaceAsync_FileChangesWhileItIsKept_DoesNotReplaceTheChange()
    {
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), Utf8("Own"));
        ILyricsFileArchive archive = Substitute.For<ILyricsFileArchive>();
        archive.KeepAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(async call =>
            {
                ReplacedLyricsFile? kept = await _archive.KeepAsync(
                    call.ArgAt<Guid>(0),
                    call.ArgAt<string>(1),
                    call.ArgAt<string>(2));

                // Someone edits the file right after it was copied.
                await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), Utf8("Edited meanwhile"));
                return kept;
            });

        LyricsFileWriteStatus status = await CreateStore(archive)
            .ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("New"));

        status.Should().Be(LyricsFileWriteStatus.BackupFailed);
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(Utf8("Edited meanwhile"));
        Directory.GetFiles(_media.Path).Should().ContainSingle();
        (await _archive.ReadAsync(_recorded.Single())).Should().Equal(Utf8("Own"));
    }

    [Test]
    public async Task ReplaceAsync_FileInUse_KeepsTheFileAndRecordsNoCopy()
    {
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), Utf8("Own"));

        LyricsFileWriteStatus status;
        await using (new FileStream(_media.Combine("Song.lrc"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            status = await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("New"));
        }

        status.Should().Be(LyricsFileWriteStatus.NotWritable);
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(Utf8("Own"));
        Directory.GetFiles(_media.Path).Should().ContainSingle();
        _recorded.Should().BeEmpty();
    }

    [Test]
    public async Task ReplaceAsync_AfterAnInterruptedRun_RemovesOnlyStaleTemporaryFiles()
    {
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), Utf8("Own"));
        string stale = _media.Combine(MediaFolderFiles.TemporaryPrefix + "old" + MediaFolderFiles.TemporaryExtension);
        string fresh = _media.Combine(MediaFolderFiles.TemporaryPrefix + "new" + MediaFolderFiles.TemporaryExtension);
        await File.WriteAllTextAsync(stale, "half");
        await File.WriteAllTextAsync(fresh, "running");
        File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddHours(-2));
        await File.WriteAllTextAsync(_media.Combine("Other.lrc"), "Untouched");

        (await _store.ReplaceAsync(MediaSource.DefaultId, "Song.lrc", Utf8("New")))
            .Should().Be(LyricsFileWriteStatus.Created);

        File.Exists(stale).Should().BeFalse();
        File.Exists(fresh).Should().BeTrue();
        (await File.ReadAllTextAsync(_media.Combine("Other.lrc"))).Should().Be("Untouched");
        (await _archive.ReadAsync(_recorded.Single())).Should().Equal(Utf8("Own"));
    }

    [Test]
    public async Task ReplaceAsync_MissingFolderOrPathOutsideTheMediaFolder_IsNotWritable()
    {
        (await _store.ReplaceAsync(MediaSource.DefaultId, "Gone/Song.lrc", Utf8("Lyrics"))).Should().Be(
            LyricsFileWriteStatus.NotWritable);
        (await _store.ReplaceAsync(MediaSource.DefaultId, "../Song.lrc", Utf8("Lyrics"))).Should().Be(
            LyricsFileWriteStatus.NotWritable);
        _recorded.Should().BeEmpty();
    }

    private static byte[] Utf8(string text)
    {
        return _utf8.GetBytes(text);
    }

    private LyricsFileStore CreateStore(ILyricsFileArchive archive)
    {
        IMediaFileLocator locator = Substitute.For<IMediaFileLocator>();
        locator.TryGetFullPath(MediaSource.DefaultId, Arg.Any<string>(), out Arg.Any<string>())
            .Returns(call =>
            {
                string relative = call.ArgAt<string>(1);
                if (relative.Contains("..", StringComparison.Ordinal))
                {
                    return false;
                }

                call[2] = _media.Combine(relative);
                return true;
            });
        return new LyricsFileStore(
            locator,
            archive,
            _trash,
            Microsoft.Extensions.Options.Options.Create(_options),
            TimeProvider.System,
            NullLogger<LyricsFileStore>.Instance);
    }
}
