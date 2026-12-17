using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;
using WaveMP.Core.Settings.Services;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Settings.Stores;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Tests.Services;

[TestFixture]
public class TrashSettingsServiceTests
{
    private ISettingsStore _store = null!;
    private SettingsSnapshot<TrashSettings> _snapshot = null!;
    private ISettingsChangeHandler<TrashSettings> _handler = null!;
    private TrashSettingsService _service = null!;
    private TrashSettings _saved = null!;

    [SetUp]
    public void SetUp()
    {
        _saved = new TrashSettings();
        _store = Substitute.For<ISettingsStore>();
        _store.GetAsync<TrashSettings>(TrashSettings.Key, Arg.Any<CancellationToken>()).Returns(_ => _saved);
        _snapshot = new SettingsSnapshot<TrashSettings>();
        _handler = Substitute.For<ISettingsChangeHandler<TrashSettings>>();
        _service = new TrashSettingsService(
            _store,
            _snapshot,
            [_handler],
            NullLogger<TrashSettingsService>.Instance);
    }

    [Test]
    public void Defaults_Always_KeepFilesThirtyDays()
    {
        new TrashSettings().RetentionDays.Should().Be(30);
    }

    [Test]
    public async Task InitializeAsync_WithSavedSettings_LoadsThemIntoTheSnapshot()
    {
        _saved = new TrashSettings { RetentionDays = 7 };

        await _service.InitializeAsync();

        _snapshot.Current.RetentionDays.Should().Be(7);
    }

    [Test]
    public async Task GetAsync_WithInvalidSavedSettings_ReturnsTheDefaults()
    {
        _saved = new TrashSettings { RetentionDays = 0 };

        (await _service.GetAsync()).RetentionDays.Should().Be(30);
    }

    [Test]
    public async Task UpdateAsync_WithAValidValue_SavesItAndTellsTheHandlers()
    {
        TrashSettingsResult result = await _service.UpdateAsync(new UpdateTrashSettingsCommand(RetentionDays: 14));

        result.IsSuccess.Should().BeTrue();
        result.Settings!.RetentionDays.Should().Be(14);
        _snapshot.Current.RetentionDays.Should().Be(14);
        await _store.Received(1).SaveAsync(
            TrashSettings.Key,
            Arg.Is<TrashSettings>(settings => settings.RetentionDays == 14),
            Arg.Any<CancellationToken>());
        await _handler.Received(1).OnSettingsChangedAsync(
            Arg.Is<TrashSettings>(settings => settings.RetentionDays == 30),
            Arg.Is<TrashSettings>(settings => settings.RetentionDays == 14),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UpdateAsync_WithoutValues_KeepsTheSavedOnes()
    {
        _saved = new TrashSettings { RetentionDays = 90 };

        TrashSettingsResult result = await _service.UpdateAsync(new UpdateTrashSettingsCommand());

        result.Settings!.RetentionDays.Should().Be(90);
    }

    [Test]
    public async Task UpdateAsync_WithAValueOutOfRange_SavesNothing()
    {
        TrashSettingsResult result = await _service.UpdateAsync(new UpdateTrashSettingsCommand(RetentionDays: 400));

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Field.Should().Be(TrashSettingsField.RetentionDays);
        await _store.DidNotReceiveWithAnyArgs().SaveAsync<TrashSettings>(default!, default!, default);
        _snapshot.Current.RetentionDays.Should().Be(30);
    }
}
