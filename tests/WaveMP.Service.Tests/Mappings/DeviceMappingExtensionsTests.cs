using AwesomeAssertions;
using WaveMP.Core.Devices.Devices;
using WaveMP.Core.Devices.Themes;
using WaveMP.Core.Devices.Validations;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;
using WaveMP.Service.Mappings;

namespace WaveMP.Service.Tests.Mappings;

[TestFixture]
public class DeviceMappingExtensionsTests
{
    [Test]
    public void ToDto_Device_CarriesAllValues()
    {
        DeviceView device = new(
            "phone",
            "Kitchen",
            "Safari · iPhone",
            "Kitchen",
            DeviceType.Phone,
            true,
            true,
            false,
            DateTimeOffset.UnixEpoch,
            new ThemeChoice("petal", ThemeAppearance.Dark));

        DeviceDto dto = device.ToDto();

        dto.Should().BeEquivalentTo(new
        {
            Id = "phone",
            Name = "Kitchen",
            ReportedName = "Safari · iPhone",
            CustomName = "Kitchen",
            Type = DeviceTypeDto.Phone,
            Online = true,
            RemoteControl = true,
            Active = false,
            LastActiveAt = DateTimeOffset.UnixEpoch,
            OwnTheme = new { Id = "petal", Appearance = ThemeAppearanceDto.Dark },
        });
    }

    [Test]
    public void ToDto_DeviceWithoutOwnTheme_HasNoOwnTheme()
    {
        DeviceView device = new(
            "phone",
            "Phone",
            "Phone",
            null,
            DeviceType.Phone,
            false,
            false,
            false,
            DateTimeOffset.UnixEpoch,
            null);

        device.ToDto().OwnTheme.Should().BeNull();
    }

    [Test]
    public void ToDto_DeviceTheme_CarriesScopeAndTheme()
    {
        DeviceThemeView theme = new(DeviceThemeScope.Device, new ThemeChoice("pinstripe", ThemeAppearance.Light));

        theme.ToDto().Should().BeEquivalentTo(new
        {
            Scope = DeviceThemeScopeDto.Device,
            Theme = new { Id = "pinstripe", Appearance = ThemeAppearanceDto.Light },
        });
    }

    [TestCase(DeviceThemeScope.Profile, DeviceThemeScopeDto.Profile)]
    [TestCase(DeviceThemeScope.Device, DeviceThemeScopeDto.Device)]
    public void DeviceThemeScope_Always_MapsBothWays(DeviceThemeScope scope, DeviceThemeScopeDto dto)
    {
        scope.ToDto().Should().Be(dto);
        dto.ToEntity().Should().Be(scope);
    }

    [Test]
    public void ToCommand_SetDeviceTheme_CarriesAllValues()
    {
        SetDeviceThemeDto request = new()
        {
            Scope = DeviceThemeScopeDto.Device,
            Id = "petal",
            Appearance = ThemeAppearanceDto.System,
        };

        request.ToCommand().Should().Be(
            new SetDeviceThemeCommand(DeviceThemeScope.Device, "petal", ThemeAppearance.System));
    }

    [TestCase(DeviceType.Desktop, DeviceTypeDto.Desktop)]
    [TestCase(DeviceType.Phone, DeviceTypeDto.Phone)]
    [TestCase(DeviceType.Tablet, DeviceTypeDto.Tablet)]
    [TestCase(DeviceType.Tv, DeviceTypeDto.Tv)]
    [TestCase(DeviceType.Watch, DeviceTypeDto.Watch)]
    [TestCase(DeviceType.Other, DeviceTypeDto.Other)]
    public void DeviceType_Always_MapsBothWays(DeviceType type, DeviceTypeDto dto)
    {
        type.ToDto().Should().Be(dto);
        dto.ToEntity().Should().Be(type);
    }

    [Test]
    public void DeviceType_EveryValue_HasADto()
    {
        Enum.GetValues<DeviceType>().Select(type => type.ToDto()).Should().OnlyHaveUniqueItems()
            .And.HaveCount(Enum.GetValues<DeviceTypeDto>().Length);
    }

    [TestCase(DeviceValidationCode.Required, ValidationErrorCodeDto.Required)]
    [TestCase(DeviceValidationCode.MaxLength, ValidationErrorCodeDto.MaxLength)]
    [TestCase(DeviceValidationCode.MinItems, ValidationErrorCodeDto.MinItems)]
    [TestCase(DeviceValidationCode.MaxItems, ValidationErrorCodeDto.MaxItems)]
    [TestCase(DeviceValidationCode.OutOfRange, ValidationErrorCodeDto.OutOfRange)]
    [TestCase(DeviceValidationCode.InvalidFormat, ValidationErrorCodeDto.InvalidFormat)]
    [TestCase(DeviceValidationCode.InvalidValue, ValidationErrorCodeDto.InvalidValue)]
    public void ValidationCode_Always_MapsToTheCodeOfTheApi(DeviceValidationCode code, ValidationErrorCodeDto dto)
    {
        code.ToDto().Should().Be(dto);
    }

    [Test]
    public void ValidationCode_EveryValue_IsMapped()
    {
        Enum.GetValues<DeviceValidationCode>().Select(code => code.ToDto()).Should().OnlyHaveUniqueItems();
    }
}
