using AwesomeAssertions;
using WaveMP.Core.Imports.Folders;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Imports.Tests.Folders;

[TestFixture]
public class ImportFailureNotesTests
{
    [TestCase(ImportErrorCode.UnsupportedFormat, "unsupported_format")]
    [TestCase(ImportErrorCode.Unreadable, "unreadable")]
    [TestCase(ImportErrorCode.MediaSourceNotWritable, "media_source_not_writable")]
    [TestCase(ImportErrorCode.Duplicate, "duplicate")]
    public void CodeOf_Always_ReturnsTheCodeOfTheApi(ImportErrorCode code, string expected)
    {
        ImportFailureNotes.CodeOf(code).Should().Be(expected);
    }

    [Test]
    public void TextOf_Always_NamesTheFileTheReasonAndTheImport()
    {
        ImportItem item = new()
        {
            Id = Guid.Parse("0193f2a0-0000-7000-8000-000000000001"),
            Origin = ImportOrigin.Folder,
            OriginPath = "Album/01 Song.flac",
            FileName = "01 Song.flac",
            Kind = MediaFileKind.Audio,
            Size = 10,
            Status = ImportStatus.Processing,
            CreatedAt = DateTimeOffset.UnixEpoch,
            UpdatedAt = DateTimeOffset.UnixEpoch,
        };

        string text = ImportFailureNotes.TextOf(
            item,
            ImportErrorCode.Protected,
            new DateTimeOffset(2026, 12, 17, 11, 30, 0, TimeSpan.FromHours(1)));

        text.Should().Contain("File: Album/01 Song.flac\n")
            .And.Contain("Reason: protected\n")
            .And.Contain("copy-protected (DRM)")
            .And.Contain("Time: 2026-12-17 10:30:00 UTC\n")
            .And.Contain("Import: 0193f2a0-0000-7000-8000-000000000001\n");
    }

    [Test]
    public void TextOf_EveryCode_HasADescription()
    {
        ImportItem item = new()
        {
            Origin = ImportOrigin.Folder,
            OriginPath = "Song.mp3",
            FileName = "Song.mp3",
            Kind = MediaFileKind.Audio,
            Size = 1,
            Status = ImportStatus.Processing,
            CreatedAt = DateTimeOffset.UnixEpoch,
            UpdatedAt = DateTimeOffset.UnixEpoch,
        };

        foreach (ImportErrorCode code in Enum.GetValues<ImportErrorCode>()
                     .Where(code => code != ImportErrorCode.Unexpected))
        {
            ImportFailureNotes.TextOf(item, code, DateTimeOffset.UnixEpoch)
                .Should().NotContain("Something went wrong", $"{code} has a description of its own");
        }
    }
}
