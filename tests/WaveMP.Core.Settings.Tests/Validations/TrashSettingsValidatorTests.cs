using AwesomeAssertions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Tests.Validations;

[TestFixture]
public class TrashSettingsValidatorTests
{
    [Test]
    public void Validate_WithDefaults_ReturnsNoErrors()
    {
        TrashSettingsValidator.Validate(new TrashSettings()).Should().BeEmpty();
    }

    [TestCase(1)]
    [TestCase(365)]
    public void Validate_WithRetentionAtTheLimits_ReturnsNoErrors(int days)
    {
        TrashSettingsValidator.Validate(new TrashSettings { RetentionDays = days }).Should().BeEmpty();
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(366)]
    public void Validate_WithRetentionOutOfRange_ReturnsOutOfRangeWithTheLimits(int days)
    {
        IReadOnlyList<TrashSettingsValidationError> errors =
            TrashSettingsValidator.Validate(new TrashSettings { RetentionDays = days });

        errors.Should().Equal(new TrashSettingsValidationError(
            TrashSettingsField.RetentionDays,
            SettingsErrorReason.OutOfRange,
            1,
            365));
    }
}
