using AwesomeAssertions;
using WaveMP.Core.Metadata.Files;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Metadata.Tests.Files;

/// <summary>
/// The shared path of checked copies of replaced pictures and lyrics files, in folders of the test.
/// </summary>
[TestFixture]
public class VerifiedCopiesTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 10, 15, 0, TimeSpan.Zero);

    private TemporaryDirectory _media = null!;
    private TemporaryDirectory _data = null!;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _data = new TemporaryDirectory();
    }

    [TearDown]
    public void TearDown()
    {
        _media.Dispose();
        _data.Dispose();
    }

    [Test]
    public async Task CopyAsync_Files_CopiesThemByteForByteIntoANewFolder()
    {
        byte[] content = [.. Enumerable.Range(0, 3000).Select(value => (byte)value)];
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), content);

        VerifiedCopyFolder first = await VerifiedCopies.CopyAsync(_data.Path, _now, [_media.Combine("Song.lrc")]);
        VerifiedCopyFolder second = await VerifiedCopies.CopyAsync(_data.Path, _now, [_media.Combine("Song.lrc")]);

        first.Path.Should().NotBe(second.Path);
        Path.GetFileName(first.Path).Should().StartWith("20261207T101500-");
        VerifiedCopy copy = first.Copies.Should().ContainSingle().Subject;
        copy.Should().BeEquivalentTo(new
        {
            OriginalPath = _media.Combine("Song.lrc"),
            FileName = "Song.lrc",
            Size = 3000L,
            Sha256 = VerifiedCopies.HashOf(content),
        });
        (await VerifiedCopies.ReadCheckedAsync(_data.Path, copy.CopyPath, copy.Size, copy.Sha256))
            .Should().Equal(content);
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(content);
    }

    [Test]
    public async Task CopyAsync_MissingOriginal_RemovesItsNewFolderAndThrows()
    {
        await File.WriteAllBytesAsync(_media.Combine("cover.jpg"), [1, 2, 3]);

        Func<Task> copy = () => VerifiedCopies.CopyAsync(
            _data.Path,
            _now,
            [_media.Combine("cover.jpg"), _media.Combine("missing.jpg")]);

        await copy.Should().ThrowAsync<IOException>();
        Directory.GetFileSystemEntries(_data.Path).Should().BeEmpty();
        (await File.ReadAllBytesAsync(_media.Combine("cover.jpg"))).Should().Equal(1, 2, 3);
    }

    [Test]
    public async Task WriteAsync_Content_WritesItAsCheckedCopyIntoANewFolder()
    {
        byte[] content = "[00:01.00]Grüße"u8.ToArray();

        VerifiedCopyFolder folder = await VerifiedCopies.WriteAsync(_data.Path, _now, "Song.lrc", content);

        Path.GetFileName(folder.Path).Should().StartWith("20261207T101500-");
        VerifiedCopy copy = folder.Copies.Should().ContainSingle().Subject;
        copy.Should().BeEquivalentTo(new
        {
            FileName = "Song.lrc",
            Size = (long)content.Length,
            Sha256 = VerifiedCopies.HashOf(content),
        });
        copy.CopyPath.Should().Be(Path.GetFileName(folder.Path) + "/Song.lrc");
        (await VerifiedCopies.ReadCheckedAsync(_data.Path, copy.CopyPath, copy.Size, copy.Sha256))
            .Should().Equal(content);
    }

    [TestCase("")]
    [TestCase("Band/Song.lrc")]
    [TestCase("../Song.lrc")]
    public async Task WriteAsync_NameWithFolder_WritesNothing(string fileName)
    {
        Func<Task> write = () => VerifiedCopies.WriteAsync(_data.Path, _now, fileName, new byte[] { 1 });

        await write.Should().ThrowAsync<ArgumentException>();
        Directory.GetFileSystemEntries(_data.Path).Should().BeEmpty();
    }

    [Test]
    public async Task Discard_RemovesOnlyTheFolderOfTheCall()
    {
        await File.WriteAllBytesAsync(_media.Combine("a.lrc"), [1]);
        VerifiedCopyFolder kept = await VerifiedCopies.CopyAsync(_data.Path, _now, [_media.Combine("a.lrc")]);
        VerifiedCopyFolder discarded = await VerifiedCopies.CopyAsync(_data.Path, _now, [_media.Combine("a.lrc")]);

        discarded.Discard().Should().BeTrue();

        Directory.Exists(discarded.Path).Should().BeFalse();
        Directory.Exists(kept.Path).Should().BeTrue();
        File.Exists(_media.Combine("a.lrc")).Should().BeTrue();
    }

    [Test]
    public async Task ReadCheckedAsync_DamagedMissingOrOutsideCopy_ReturnsNull()
    {
        await File.WriteAllBytesAsync(_media.Combine("a.lrc"), [1, 2, 3]);
        VerifiedCopy copy = (await VerifiedCopies.CopyAsync(_data.Path, _now, [_media.Combine("a.lrc")])).Copies[0];
        await File.WriteAllBytesAsync(VerifiedCopies.PathOf(_data.Path, copy.CopyPath)!, [1, 2, 4]);

        (await VerifiedCopies.ReadCheckedAsync(_data.Path, copy.CopyPath, copy.Size, copy.Sha256)).Should().BeNull();
        (await VerifiedCopies.ReadCheckedAsync(_data.Path, copy.CopyPath, 4, copy.Sha256)).Should().BeNull();
        (await VerifiedCopies.ReadCheckedAsync(_data.Path, "gone/a.lrc", 3, copy.Sha256)).Should().BeNull();
        VerifiedCopies.PathOf(_data.Path, "../a.lrc").Should().BeNull();
        VerifiedCopies.Exists(_data.Path, "../a.lrc").Should().BeFalse();
        VerifiedCopies.Exists(_data.Path, copy.CopyPath).Should().BeTrue();
    }

    [Test]
    public async Task WriteCheckedAsync_ExistingFile_NeverReplacesIt()
    {
        await File.WriteAllBytesAsync(_media.Combine("Song.lrc"), [7]);

        Func<Task> write = () => MediaFolderFiles.WriteCheckedAsync(
            _media.Combine("Song.lrc"),
            new byte[] { 1 },
            CancellationToken.None);

        await write.Should().ThrowAsync<IOException>();
        (await File.ReadAllBytesAsync(_media.Combine("Song.lrc"))).Should().Equal(7);
    }

    [Test]
    public void StaleTemporariesIn_ListsOnlyOldTemporaryFilesOfWaveMp()
    {
        string stale = _media.Combine(MediaFolderFiles.TemporaryPrefix + "a" + MediaFolderFiles.TemporaryExtension);
        string fresh = _media.Combine(MediaFolderFiles.TemporaryPrefix + "b" + MediaFolderFiles.TemporaryExtension);
        string other = _media.Combine(".hidden.tmp");
        foreach (string file in (string[])[stale, fresh, other])
        {
            File.WriteAllBytes(file, [0]);
            File.SetLastWriteTimeUtc(file, _now.UtcDateTime.AddHours(-3));
        }

        File.SetLastWriteTimeUtc(fresh, _now.UtcDateTime.AddMinutes(-5));

        MediaFolderFiles.StaleTemporariesIn(_media.Path, _now).Should().Equal(stale);
        MediaFolderFiles.TemporaryPathIn(_media.Path).Should().StartWith(
            _media.Combine(MediaFolderFiles.TemporaryPrefix)).And.EndWith(MediaFolderFiles.TemporaryExtension);
    }
}
