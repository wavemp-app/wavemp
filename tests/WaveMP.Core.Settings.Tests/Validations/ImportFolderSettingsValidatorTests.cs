using AwesomeAssertions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Tests.Validations;

[TestFixture]
public class ImportFolderSettingsValidatorTests
{
    [Test]
    public void Validate_WithDefaults_ReturnsNoErrors()
    {
        ImportFolderSettingsValidator.Validate(new ImportFolderSettings()).Should().BeEmpty();
    }

    [TestCase(10)]
    [TestCase(3600)]
    public void Validate_WithIntervalAtTheLimits_ReturnsNoErrors(int seconds)
    {
        ImportFolderSettingsValidator.Validate(new ImportFolderSettings { PollingIntervalSeconds = seconds })
            .Should().BeEmpty();
    }

    [TestCase(0)]
    [TestCase(9)]
    [TestCase(3601)]
    public void Validate_WithIntervalOutOfRange_ReturnsOutOfRangeWithTheLimits(int seconds)
    {
        IReadOnlyList<ImportFolderSettingsValidationError> errors =
            ImportFolderSettingsValidator.Validate(new ImportFolderSettings { PollingIntervalSeconds = seconds });

        errors.Should().Equal(new ImportFolderSettingsValidationError(
            ImportFolderSettingsField.PollingIntervalSeconds,
            SettingsErrorReason.OutOfRange,
            10,
            3600));
    }

    [Test]
    public void Validate_WithAnUnknownDuplicateHandling_ReturnsInvalid()
    {
        IReadOnlyList<ImportFolderSettingsValidationError> errors = ImportFolderSettingsValidator.Validate(
            new ImportFolderSettings { DuplicateHandling = (ImportDuplicateHandling)7 });

        errors.Should().Equal(new ImportFolderSettingsValidationError(
            ImportFolderSettingsField.DuplicateHandling,
            SettingsErrorReason.Invalid));
    }
}
