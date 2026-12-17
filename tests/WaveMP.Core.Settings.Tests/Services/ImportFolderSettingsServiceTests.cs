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
public class ImportFolderSettingsServiceTests
{
    private ISettingsStore _store = null!;
    private SettingsSnapshot<ImportFolderSettings> _snapshot = null!;
    private ISettingsChangeHandler<ImportFolderSettings> _handler = null!;
    private ImportFolderSettingsService _service = null!;
    private ImportFolderSettings _saved = null!;

    [SetUp]
    public void SetUp()
    {
        _saved = new ImportFolderSettings();
        _store = Substitute.For<ISettingsStore>();
        _store.GetAsync<ImportFolderSettings>(ImportFolderSettings.Key, Arg.Any<CancellationToken>())
            .Returns(_ => _saved);
        _snapshot = new SettingsSnapshot<ImportFolderSettings>();
        _handler = Substitute.For<ISettingsChangeHandler<ImportFolderSettings>>();
        _service = new ImportFolderSettingsService(
            _store,
            _snapshot,
            [_handler],
            NullLogger<ImportFolderSettingsService>.Instance);
    }

    [Test]
    public void Defaults_Always_WatchEveryMinuteAndSendDuplicatesToTheReview()
    {
        ImportFolderSettings defaults = new();

        defaults.Enabled.Should().BeTrue();
        defaults.PollingIntervalSeconds.Should().Be(60);
        defaults.DuplicateHandling.Should().Be(ImportDuplicateHandling.Review);
    }

    [Test]
    public async Task InitializeAsync_WithSavedSettings_LoadsThemIntoTheSnapshot()
    {
        _saved = new ImportFolderSettings { Enabled = false, PollingIntervalSeconds = 300 };

        await _service.InitializeAsync();

        _snapshot.Current.Enabled.Should().BeFalse();
        _snapshot.Current.PollingIntervalSeconds.Should().Be(300);
    }

    [Test]
    public async Task GetAsync_WithInvalidSavedSettings_ReturnsTheDefaults()
    {
        _saved = new ImportFolderSettings { Enabled = false, PollingIntervalSeconds = 1 };

        ImportFolderSettings settings = await _service.GetAsync();

        settings.Enabled.Should().BeTrue();
        settings.PollingIntervalSeconds.Should().Be(60);
    }

    [Test]
    public async Task UpdateAsync_WithValidValues_SavesThemAndTellsTheHandlers()
    {
        ImportFolderSettingsResult result = await _service.UpdateAsync(new UpdateImportFolderSettingsCommand(
            Enabled: false,
            PollingIntervalSeconds: 30,
            DuplicateHandling: ImportDuplicateHandling.Skip));

        result.IsSuccess.Should().BeTrue();
        result.Settings!.Enabled.Should().BeFalse();
        result.Settings.PollingIntervalSeconds.Should().Be(30);
        result.Settings.DuplicateHandling.Should().Be(ImportDuplicateHandling.Skip);
        _snapshot.Current.DuplicateHandling.Should().Be(ImportDuplicateHandling.Skip);
        await _store.Received(1).SaveAsync(
            ImportFolderSettings.Key,
            Arg.Is<ImportFolderSettings>(settings => settings.PollingIntervalSeconds == 30),
            Arg.Any<CancellationToken>());
        await _handler.Received(1).OnSettingsChangedAsync(
            Arg.Is<ImportFolderSettings>(settings => settings.Enabled),
            Arg.Is<ImportFolderSettings>(settings => !settings.Enabled),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UpdateAsync_WithoutValues_KeepsTheSavedOnes()
    {
        _saved = new ImportFolderSettings
        {
            Enabled = false,
            PollingIntervalSeconds = 120,
            DuplicateHandling = ImportDuplicateHandling.Skip,
        };

        ImportFolderSettingsResult result = await _service.UpdateAsync(new UpdateImportFolderSettingsCommand());

        result.Settings!.Enabled.Should().BeFalse();
        result.Settings.PollingIntervalSeconds.Should().Be(120);
        result.Settings.DuplicateHandling.Should().Be(ImportDuplicateHandling.Skip);
    }

    [Test]
    public async Task UpdateAsync_WithAnIntervalOutOfRange_SavesNothing()
    {
        ImportFolderSettingsResult result = await _service.UpdateAsync(
            new UpdateImportFolderSettingsCommand(PollingIntervalSeconds: 5));

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle()
            .Which.Field.Should().Be(ImportFolderSettingsField.PollingIntervalSeconds);
        await _store.DidNotReceiveWithAnyArgs().SaveAsync<ImportFolderSettings>(default!, default!, default);
        _snapshot.Current.PollingIntervalSeconds.Should().Be(60);
    }
}
