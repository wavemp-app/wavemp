using AwesomeAssertions;
using WaveMP.Core.Devices.Coordination;
using WaveMP.Core.Devices.Devices;
using WaveMP.Core.Devices.Tests.Fakes;
using WaveMP.Core.Devices.Themes;
using WaveMP.Core.Devices.Validations;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Devices.Tests.Themes;

[TestFixture]
public class DeviceThemeServiceTests
{
    private DeviceTestContext _context = null!;
    private Guid _userId;

    [SetUp]
    public void SetUp()
    {
        _context = new DeviceTestContext();
        _userId = _context.AddProfile("daylight", ThemeAppearance.Light);
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
    }

    [Test]
    public async Task GetAsync_DeviceWithoutOwnTheme_ReturnsTheThemeOfTheProfile()
    {
        await _context.RegisterAsync(_userId, "laptop");

        DeviceThemeView? theme = await _context.Themes.GetAsync(_userId, "laptop");

        theme.Should().Be(new DeviceThemeView(
            DeviceThemeScope.Profile,
            new ThemeChoice("daylight", ThemeAppearance.Light)));
    }

    [Test]
    public async Task GetAsync_UnknownDevice_ReturnsTheThemeOfTheProfile()
    {
        DeviceThemeView? theme = await _context.Themes.GetAsync(_userId, "new-browser");

        theme!.Scope.Should().Be(DeviceThemeScope.Profile);
        theme.Theme.ThemeId.Should().Be("daylight");
    }

    [Test]
    public async Task GetAsync_UnknownProfile_ReturnsNull()
    {
        (await _context.Themes.GetAsync(Guid.NewGuid(), "laptop")).Should().BeNull();
    }

    [Test]
    public async Task SetAsync_OwnTheme_OnlyThisDeviceShowsIt()
    {
        await _context.RegisterAsync(_userId, "windows");
        await _context.RegisterAsync(_userId, "mac");
        await _context.RegisterAsync(_userId, "iphone");

        DeviceThemeResult mac = await SetOwnAsync("mac", "pinstripe", ThemeAppearance.System);
        DeviceThemeResult iphone = await SetOwnAsync("iphone", "petal", ThemeAppearance.Dark);

        mac.Status.Should().Be(DeviceThemeStatus.Saved);
        mac.Theme.Should().Be(new DeviceThemeView(
            DeviceThemeScope.Device,
            new ThemeChoice("pinstripe", ThemeAppearance.System)));
        iphone.Theme!.Theme.Should().Be(new ThemeChoice("petal", ThemeAppearance.Dark));
        (await _context.Themes.GetAsync(_userId, "windows"))!.Should().Be(new DeviceThemeView(
            DeviceThemeScope.Profile,
            new ThemeChoice("daylight", ThemeAppearance.Light)));
        (await _context.Themes.GetAsync(_userId, "mac"))!.Theme.ThemeId.Should().Be("pinstripe");
        (await _context.Themes.GetAsync(_userId, "iphone"))!.Theme.ThemeId.Should().Be("petal");
    }

    [Test]
    public async Task SetAsync_OwnTheme_TellsTheOpenDevices()
    {
        DeviceConnection windows = await _context.RegisterAsync(_userId, "windows");
        await _context.RegisterAsync(_userId, "iphone");
        _context.Notifier.Clear();

        await SetOwnAsync("iphone", "petal", ThemeAppearance.Dark);

        _context.Notifier.Of<IReadOnlyList<DeviceView>>(windows.ConnectionId).Single()
            .Single(device => device.Id == "iphone").OwnTheme
            .Should().Be(new ThemeChoice("petal", ThemeAppearance.Dark));
    }

    [Test]
    public async Task SetAsync_ScopeProfile_LetsTheDeviceShowTheThemeOfTheProfileAgain()
    {
        await _context.RegisterAsync(_userId, "iphone");
        await SetOwnAsync("iphone", "petal", ThemeAppearance.Dark);

        DeviceThemeResult result = await _context.Themes.SetAsync(
            _userId,
            "iphone",
            new SetDeviceThemeCommand(DeviceThemeScope.Profile, "ignored", ThemeAppearance.Dark));

        result.Status.Should().Be(DeviceThemeStatus.Saved);
        result.Theme.Should().Be(new DeviceThemeView(
            DeviceThemeScope.Profile,
            new ThemeChoice("daylight", ThemeAppearance.Light)));
        (await _context.Repository.FindAsync(_userId, "iphone"))!.ThemeId.Should().BeNull();
    }

    [Test]
    public async Task SetAsync_ClosedDevice_SetsItsTheme()
    {
        await _context.Repository.RegisterAsync(_userId, "tv", "TV", DeviceType.Tv, DeviceTestContext.Start);

        DeviceThemeResult result = await SetOwnAsync("tv", "midnight", ThemeAppearance.Dark);

        result.Status.Should().Be(DeviceThemeStatus.Saved);
    }

    [Test]
    public async Task SetAsync_UnknownDeviceOrDeviceOfAnotherProfile_ReturnsNotFound()
    {
        Guid other = _context.AddProfile();
        await _context.RegisterAsync(other, "iphone");

        DeviceThemeResult unknown = await SetOwnAsync("tablet", "petal", ThemeAppearance.Dark);
        DeviceThemeResult foreign = await SetOwnAsync("iphone", "petal", ThemeAppearance.Dark);

        unknown.Status.Should().Be(DeviceThemeStatus.NotFound);
        foreign.Status.Should().Be(DeviceThemeStatus.NotFound);
        (await _context.Repository.FindAsync(other, "iphone"))!.ThemeId.Should().BeNull();
    }

    [Test]
    public async Task SetAsync_InvalidChoice_ReturnsTheErrorsAndChangesNothing()
    {
        await _context.RegisterAsync(_userId, "iphone");

        DeviceThemeResult result = await _context.Themes.SetAsync(
            _userId,
            "iphone",
            new SetDeviceThemeCommand(DeviceThemeScope.Device, null, null));

        result.Status.Should().Be(DeviceThemeStatus.Invalid);
        result.Errors.Should().BeEquivalentTo(
        [
            new DeviceValidationError("id", DeviceValidationCode.Required),
            new DeviceValidationError("appearance", DeviceValidationCode.Required),
        ]);
        (await _context.Repository.FindAsync(_userId, "iphone"))!.ThemeId.Should().BeNull();
    }

    [Test]
    public async Task ThemeOfTheProfile_Changed_ReachesOnlyDevicesWithoutOwnTheme()
    {
        await _context.RegisterAsync(_userId, "windows");
        await _context.RegisterAsync(_userId, "iphone");
        await SetOwnAsync("iphone", "petal", ThemeAppearance.Dark);

        User user = (await _context.Users.FindAsync(_userId))!;
        user.Settings!.ThemeId = "clear-glass";

        (await _context.Themes.GetAsync(_userId, "windows"))!.Theme.ThemeId.Should().Be("clear-glass");
        (await _context.Themes.GetAsync(_userId, "iphone"))!.Theme.ThemeId.Should().Be("petal");
    }

    private Task<DeviceThemeResult> SetOwnAsync(string deviceId, string themeId, ThemeAppearance appearance)
    {
        return _context.Themes.SetAsync(
            _userId,
            deviceId,
            new SetDeviceThemeCommand(DeviceThemeScope.Device, themeId, appearance));
    }
}
