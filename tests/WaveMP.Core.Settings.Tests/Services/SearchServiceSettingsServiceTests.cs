using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Settings.Stores;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Tests.Services;

[TestFixture]
public class SearchServiceSettingsServiceTests
{
    private ISettingsStore _store = null!;
    private SettingsSnapshot<SearchServiceSettings> _snapshot = null!;
    private SearchServiceSettingsService _service = null!;
    private SearchServiceSettings _saved = null!;

    [SetUp]
    public void SetUp()
    {
        _saved = new SearchServiceSettings();
        _store = Substitute.For<ISettingsStore>();
        _store.GetAsync<SearchServiceSettings>(SearchServiceSettings.Key, Arg.Any<CancellationToken>())
            .Returns(_ => _saved);
        _snapshot = new SettingsSnapshot<SearchServiceSettings>();
        _service = new SearchServiceSettingsService(
            _store,
            _snapshot,
            NullLogger<SearchServiceSettingsService>.Instance);
    }

    [Test]
    public async Task UpdateAsync_NewOrder_SavesItWithTheMissingDefaultsAndReplacesTheSnapshot()
    {
        SearchServiceSettingsResult result = await _service.UpdateAsync(new UpdateSearchServiceSettingsCommand(
            [
                new SearchServiceEntry
                {
                    Service = SearchService.Custom,
                    Name = "Shop",
                    UrlTemplate = "https://shop.example/?q={query}",
                },
                new SearchServiceEntry { Service = SearchService.Bandcamp, Hidden = true },
            ]));

        result.IsSuccess.Should().BeTrue();
        result.Settings!.Services.Should().HaveCount(SearchServiceSettings.DefaultServices.Count + 1);
        result.Settings.Services.Take(2).Select(entry => (entry.Service, entry.Hidden))
            .Should().Equal((SearchService.Custom, false), (SearchService.Bandcamp, true));
        _snapshot.Current.Should().BeSameAs(result.Settings);
        await _store.Received(1).SaveAsync(
            SearchServiceSettings.Key,
            result.Settings,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UpdateAsync_Invalid_SavesNothing()
    {
        SearchServiceSettingsResult result = await _service.UpdateAsync(new UpdateSearchServiceSettingsCommand(
            [new SearchServiceEntry { Service = SearchService.Custom, Name = "Shop", UrlTemplate = "nope" }]));

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Equal(new SearchServiceSettingsValidationError(
            0,
            SearchServiceSettingsField.UrlTemplate,
            SettingsErrorReason.QueryMissing));
        await _store.DidNotReceiveWithAnyArgs().SaveAsync<SearchServiceSettings>(default!, default!, default);
    }

    [Test]
    public async Task UpdateAsync_WithoutList_KeepsTheSavedOne()
    {
        _saved = new SearchServiceSettings
        {
            Services = [new SearchServiceEntry { Service = SearchService.Qobuz, Hidden = true }],
        };

        SearchServiceSettingsResult result = await _service.UpdateAsync(new UpdateSearchServiceSettingsCommand());

        result.Settings!.Services[0].Should().BeEquivalentTo(
            new SearchServiceEntry { Service = SearchService.Qobuz, Hidden = true });
    }

    [Test]
    public async Task GetAsync_InvalidSavedSettings_ReturnsTheDefaults()
    {
        _saved = new SearchServiceSettings
        {
            Services =
            [
                new SearchServiceEntry { Service = SearchService.Spotify },
                new SearchServiceEntry { Service = SearchService.Spotify },
            ],
        };

        SearchServiceSettings settings = await _service.GetAsync();

        settings.Services.Select(entry => entry.Service).Should().Equal(SearchServiceSettings.DefaultServices);
    }
}
