using AwesomeAssertions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Tests.Validations;

[TestFixture]
public class LibrarySettingsValidatorTests
{
    [Test]
    public void Validate_Defaults_HasNoErrors()
    {
        LibrarySettings defaults = new();

        IReadOnlyList<SettingsValidationError> errors =
            LibrarySettingsValidator.Validate(LibrarySettingsValidator.Normalize(defaults));

        errors.Should().BeEmpty();
        LibrarySettingsValidator.Normalize(defaults).Should().BeEquivalentTo(defaults);
    }

    [Test]
    public void Normalize_Lists_TrimsLowersRemovesDotsEmptyAndDuplicateEntries()
    {
        LibrarySettings settings = new()
        {
            AudioExtensions = [" .MP3", "flac", "", "  ", "Mp3", "..ogg"],
        };

        LibrarySettings normalized = LibrarySettingsValidator.Normalize(settings);

        normalized.AudioExtensions.Should().Equal("mp3", "flac", "ogg");
    }

    [TestCase(14, true)]
    [TestCase(15, false)]
    [TestCase(1440, false)]
    [TestCase(1441, true)]
    [TestCase(-1, true)]
    public void Validate_ScanInterval_MustBeWithinRange(int minutes, bool invalid)
    {
        LibrarySettings settings = new() { ScanIntervalMinutes = minutes };

        IReadOnlyList<SettingsValidationError> errors = LibrarySettingsValidator.Validate(settings);

        if (invalid)
        {
            errors.Should().Equal(
                new SettingsValidationError(
                    LibrarySettingsField.ScanIntervalMinutes,
                    SettingsErrorReason.OutOfRange,
                    15,
                    1440));
        }
        else
        {
            errors.Should().BeEmpty();
        }
    }

    [TestCase("mp-3")]
    [TestCase("abcdefghijk")]
    [TestCase("mp3!")]
    [TestCase("ä")]
    public void Validate_ExtensionWithInvalidForm_IsInvalid(string extension)
    {
        LibrarySettings settings = LibrarySettingsValidator.Normalize(new LibrarySettings
        {
            ImageExtensions = ["jpg", extension],
        });

        IReadOnlyList<SettingsValidationError> errors = LibrarySettingsValidator.Validate(settings);

        errors.Should().Equal(
            new SettingsValidationError(LibrarySettingsField.ImageExtensions, SettingsErrorReason.Invalid));
    }

    [Test]
    public void Validate_ExtensionInTwoLists_ReportsTheLaterList()
    {
        LibrarySettings settings = new() { AudioExtensions = ["mp3", "mp4"], VideoExtensions = ["mp4", "mkv"] };

        IReadOnlyList<SettingsValidationError> errors = LibrarySettingsValidator.Validate(settings);

        errors.Should().Equal(
            new SettingsValidationError(LibrarySettingsField.VideoExtensions, SettingsErrorReason.Overlap));
    }

    [Test]
    public void Validate_ExtensionOfLyricsFiles_IsAnOverlap()
    {
        LibrarySettings settings = new() { AudioExtensions = ["mp3", "lrc"] };

        IReadOnlyList<SettingsValidationError> errors = LibrarySettingsValidator.Validate(settings);

        errors.Should().Equal(
            new SettingsValidationError(LibrarySettingsField.AudioExtensions, SettingsErrorReason.Overlap));
    }

    [Test]
    public void DownloadLyrics_ByDefault_IsOff()
    {
        new LibrarySettings().DownloadLyrics.Should().BeFalse();
        LibrarySettingsValidator.Normalize(new LibrarySettings { DownloadLyrics = true }).DownloadLyrics
            .Should().BeTrue();
    }

    [Test]
    public void SubsonicDownloads_ByDefault_AreOff()
    {
        new LibrarySettings().SubsonicDownloads.Should().BeFalse();
        LibrarySettingsValidator.Normalize(new LibrarySettings { SubsonicDownloads = true }).SubsonicDownloads
            .Should().BeTrue();
    }

    [Test]
    public void Validate_ImageExtensionThatIsAlsoVideo_IsAnOverlap()
    {
        LibrarySettings settings = new() { ImageExtensions = ["jpg", "mkv"] };

        IReadOnlyList<SettingsValidationError> errors = LibrarySettingsValidator.Validate(settings);

        errors.Should().Equal(
            new SettingsValidationError(LibrarySettingsField.ImageExtensions, SettingsErrorReason.Overlap));
    }

    [Test]
    public void Validate_TooManyEntries_IsReported()
    {
        LibrarySettings settings = new()
        {
            AudioExtensions = [.. Enumerable.Range(0, 51).Select(index => $"a{index}")],
            ImageExtensions = [.. Enumerable.Range(0, 51).Select(index => $"i{index}")],
        };

        IReadOnlyList<SettingsValidationError> errors = LibrarySettingsValidator.Validate(settings);

        errors.Should().BeEquivalentTo(
        [
            new SettingsValidationError(LibrarySettingsField.AudioExtensions, SettingsErrorReason.TooMany, Maximum: 50),
            new SettingsValidationError(LibrarySettingsField.ImageExtensions, SettingsErrorReason.TooMany, Maximum: 50),
        ]);
    }

    [Test]
    public void Validate_NoAudioAndNoVideoExtensions_IsEmpty()
    {
        LibrarySettings settings = new() { AudioExtensions = [], VideoExtensions = [], ImageExtensions = [] };

        IReadOnlyList<SettingsValidationError> errors = LibrarySettingsValidator.Validate(settings);

        errors.Should().BeEquivalentTo(
        [
            new SettingsValidationError(LibrarySettingsField.AudioExtensions, SettingsErrorReason.Empty),
            new SettingsValidationError(LibrarySettingsField.VideoExtensions, SettingsErrorReason.Empty),
        ]);
    }

    [Test]
    public void Validate_OnlyVideoExtensions_IsValid()
    {
        LibrarySettings settings = new() { AudioExtensions = [], ImageExtensions = [] };

        LibrarySettingsValidator.Validate(settings).Should().BeEmpty();
    }

    [Test]
    public void PlaceholderGenres_ByDefault_AreTheCommonPlaceholders()
    {
        new LibrarySettings().PlaceholderGenres.Should().Equal("Music", "Other", "Unknown", "Misc", "Default", "None");
    }

    [Test]
    public void Normalize_PlaceholderGenres_TrimsAndRemovesEmptyAndEntriesWithTheSameNormalizedName()
    {
        LibrarySettings settings = new()
        {
            PlaceholderGenres = ["  Music ", "MUSIC", "", "  ", "Sonstige  Musik", "m-u-s-i-c"],
        };

        LibrarySettings normalized = LibrarySettingsValidator.Normalize(settings);

        normalized.PlaceholderGenres.Should().Equal("Music", "Sonstige Musik");
    }

    [Test]
    public void Validate_PlaceholderGenres_MayBeEmpty()
    {
        LibrarySettingsValidator.Validate(new LibrarySettings { PlaceholderGenres = [] }).Should().BeEmpty();
    }

    [Test]
    public void Validate_TooManyOrTooLongPlaceholderGenres_AreReported()
    {
        LibrarySettings many = new() { PlaceholderGenres = [.. Enumerable.Range(0, 51).Select(index => $"g{index}")] };
        LibrarySettings longer = new() { PlaceholderGenres = [new string('x', PlaceholderGenres.MaxLength + 1)] };

        LibrarySettingsValidator.Validate(many).Should().Equal(
            new SettingsValidationError(
                LibrarySettingsField.PlaceholderGenres,
                SettingsErrorReason.TooMany,
                Maximum: 50));
        LibrarySettingsValidator.Validate(longer).Should().Equal(
            new SettingsValidationError(
                LibrarySettingsField.PlaceholderGenres,
                SettingsErrorReason.TooLong,
                Maximum: PlaceholderGenres.MaxLength));
    }

    [Test]
    public void IsUnknown_GenreOfTheList_ComparesTheNormalizedNames()
    {
        IReadOnlySet<string> keys = PlaceholderGenres.KeysOf(new LibrarySettings());

        PlaceholderGenres.IsUnknown("music", keys).Should().BeTrue();
        PlaceholderGenres.IsUnknown("  M.U.S.I.C. ", keys).Should().BeTrue();
        PlaceholderGenres.IsUnknown(null, keys).Should().BeTrue();
        PlaceholderGenres.IsUnknown("", keys).Should().BeTrue();
        PlaceholderGenres.IsUnknown("Metal", keys).Should().BeFalse();
        PlaceholderGenres.IsUnknown("World Music", keys).Should().BeFalse();
    }
}
