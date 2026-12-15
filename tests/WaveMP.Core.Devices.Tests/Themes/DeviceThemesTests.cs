using AwesomeAssertions;
using WaveMP.Core.Devices.Themes;
using WaveMP.Core.Devices.Validations;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Devices.Tests.Themes;

[TestFixture]
public class DeviceThemesTests
{
    private static readonly UserSettings _settings = new()
    {
        ThemeId = "daylight",
        ThemeAppearance = ThemeAppearance.Dark,
    };

    [Test]
    public void Resolve_DeviceWithOwnTheme_ReturnsItsTheme()
    {
        DeviceThemeView theme = DeviceThemes.Resolve(Device("petal", ThemeAppearance.Light), _settings);

        theme.Should().Be(new DeviceThemeView(
            DeviceThemeScope.Device,
            new ThemeChoice("petal", ThemeAppearance.Light)));
    }

    [Test]
    public void Resolve_DeviceWithoutOwnTheme_ReturnsTheThemeOfTheProfile()
    {
        DeviceThemeView theme = DeviceThemes.Resolve(Device(null, null), _settings);

        theme.Should().Be(new DeviceThemeView(
            DeviceThemeScope.Profile,
            new ThemeChoice("daylight", ThemeAppearance.Dark)));
    }

    [Test]
    public void Resolve_UnknownDevice_ReturnsTheThemeOfTheProfile()
    {
        DeviceThemes.Resolve(null, _settings).Scope.Should().Be(DeviceThemeScope.Profile);
    }

    [Test]
    public void OwnThemeOf_OnlyIdOrAppearance_ReturnsNull()
    {
        DeviceThemes.OwnThemeOf(Device("petal", null)).Should().BeNull();
        DeviceThemes.OwnThemeOf(Device(null, ThemeAppearance.Dark)).Should().BeNull();
    }

    [Test]
    public void Validate_ScopeProfile_IgnoresIdAndAppearance()
    {
        DeviceThemes.Validate(new SetDeviceThemeCommand(DeviceThemeScope.Profile, "Not Valid!", null))
            .Should().BeEmpty();
    }

    [Test]
    public void Validate_ValidOwnTheme_ReturnsNoErrors()
    {
        DeviceThemes.Validate(new SetDeviceThemeCommand(DeviceThemeScope.Device, "clear-glass", ThemeAppearance.Dark))
            .Should().BeEmpty();
    }

    [TestCase("", DeviceValidationCode.Required)]
    [TestCase("Petal", DeviceValidationCode.InvalidFormat)]
    [TestCase("clear--glass", DeviceValidationCode.InvalidFormat)]
    [TestCase("petal\n", DeviceValidationCode.InvalidFormat)]
    public void Validate_InvalidId_ReturnsTheCode(string id, DeviceValidationCode code)
    {
        DeviceThemes.Validate(new SetDeviceThemeCommand(DeviceThemeScope.Device, id, ThemeAppearance.System))
            .Should().ContainSingle().Which.Should().Be(new DeviceValidationError("id", code));
    }

    [Test]
    public void Validate_TooLongId_ReturnsMaxLength()
    {
        DeviceThemes.Validate(new SetDeviceThemeCommand(
                DeviceThemeScope.Device,
                new string('a', 65),
                ThemeAppearance.System))
            .Should().ContainSingle().Which.Should().Be(
                new DeviceValidationError("id", DeviceValidationCode.MaxLength, Max: 64));
    }

    [Test]
    public void Validate_UndefinedValues_ReturnInvalidValue()
    {
        DeviceThemes.Validate(new SetDeviceThemeCommand((DeviceThemeScope)7, null, null))
            .Should().ContainSingle().Which.Field.Should().Be("scope");
        DeviceThemes.Validate(new SetDeviceThemeCommand(DeviceThemeScope.Device, "petal", (ThemeAppearance)9))
            .Should().ContainSingle().Which.Should().Be(
                new DeviceValidationError("appearance", DeviceValidationCode.InvalidValue));
    }

    private static Device Device(string? themeId, ThemeAppearance? appearance)
    {
        return new Device
        {
            UserId = Guid.NewGuid(),
            DeviceId = "device",
            ReportedName = "Device",
            Type = DeviceType.Desktop,
            CreatedAt = DateTimeOffset.UnixEpoch,
            LastActiveAt = DateTimeOffset.UnixEpoch,
            ThemeId = themeId,
            ThemeAppearance = appearance,
        };
    }
}
