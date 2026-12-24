using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Core.Playlists.Imports.Tables;
using WaveMP.Core.Playlists.Options;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using PlaylistImportPreset = WaveMP.Core.Playlists.Imports.Presets.PlaylistImportPreset;
using StoredPreset = WaveMP.Data.Entities.PlaylistImportPreset;

namespace WaveMP.Core.Playlists.Tests.Imports.Presets;

[TestFixture]
public class PlaylistImportPresetServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _userId = Guid.CreateVersion7();
    private IPlaylistImportPresetRepository _repository = null!;
    private PlaylistImportPresetService _service = null!;
    private List<StoredPreset> _stored = null!;

    [SetUp]
    public void SetUp()
    {
        _stored = [];
        _repository = Substitute.For<IPlaylistImportPresetRepository>();
        _repository.ListAsync(_userId, Arg.Any<CancellationToken>()).Returns(_ => _stored);
        _repository.AddAsync(Arg.Any<StoredPreset>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        TimeProvider timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(_now);
        _service = new PlaylistImportPresetService(
            _repository,
            timeProvider,
            Microsoft.Extensions.Options.Options.Create(new PlaylistOptions { MaxImportPresetsPerUser = 7 }));
    }

    [Test]
    public async Task CreateAsync_ValidMapping_StoresTheMappedColumnsByName()
    {
        PresetCreateResult result = await _service.CreateAsync(
            _userId,
            "  My Tool  ",
            false,
            TableDelimiter.Semicolon,
            true,
            [
                new PresetColumn(PlaylistField.Title, ["Song"]),
                new PresetColumn(PlaylistField.Ignore, ["Id"]),
                new PresetColumn(PlaylistField.Artists, ["Band"]),
            ]);

        result.Status.Should().Be(PresetCreateStatus.Created);
        result.Preset.Should().BeEquivalentTo(new PlaylistImportPreset(
            result.Preset!.Id,
            "My Tool",
            PresetKind.Personal,
            false,
            TableDelimiter.Semicolon,
            true,
            [new PresetColumn(PlaylistField.Title, ["Song"]), new PresetColumn(PlaylistField.Artists, ["Band"])],
            []));
        await _repository.Received(1).AddAsync(
            Arg.Is<StoredPreset>(preset => preset.UserId == _userId
                && preset.Name == "My Tool"
                && preset.Delimiter == "Semicolon"
                && preset.CreatedAt == _now
                && preset.Columns.Count == 2
                && preset.Columns[1].Field == "Artists"
                && preset.Columns[1].Name == "Band"),
            7,
            Arg.Any<CancellationToken>());
    }

    [TestCase("", "name", PresetValidationCode.Required)]
    [TestCase("tab\there", "name", PresetValidationCode.InvalidFormat)]
    public async Task CreateAsync_InvalidName_IsRefused(string name, string field, PresetValidationCode code)
    {
        PresetCreateResult result = await _service.CreateAsync(
            _userId,
            name,
            false,
            null,
            null,
            [new PresetColumn(PlaylistField.Title, ["Song"])]);

        result.Should().BeEquivalentTo(PresetCreateResult.Invalid(field, code));
    }

    [Test]
    public async Task CreateAsync_LongNameOrNoTitle_IsRefused()
    {
        (await _service.CreateAsync(_userId, new string('x', 101), false, null, null, []))
            .Should().BeEquivalentTo(PresetCreateResult.Invalid("name", PresetValidationCode.MaxLength, 100));
        (await _service.CreateAsync(
                _userId,
                "x",
                false,
                null,
                null,
                [new PresetColumn(PlaylistField.Album, ["A"])]))
            .Should().BeEquivalentTo(PresetCreateResult.Invalid("columns", PresetValidationCode.Required));
    }

    [Test]
    public async Task CreateAsync_LimitReachedOrDeletedProfile_TellsSo()
    {
        PresetColumn[] columns = [new PresetColumn(PlaylistField.Title, ["Song"])];
        _repository.AddAsync(Arg.Any<StoredPreset>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(false);
        (await _service.CreateAsync(_userId, "x", false, null, null, columns)).Status
            .Should().Be(PresetCreateStatus.LimitReached);

        _repository.AddAsync(Arg.Any<StoredPreset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns<bool>(_ => throw new UserNotFoundException(_userId));
        (await _service.CreateAsync(_userId, "x", false, null, null, columns)).Status
            .Should().Be(PresetCreateStatus.UserNotFound);
    }

    [Test]
    public async Task ListAsync_ShippedThenPersonalPresets_IsPaged()
    {
        _stored.Add(Stored("Mine"));

        Page<PlaylistImportPreset> first = await _service.ListAsync(_userId, 0, 2);
        Page<PlaylistImportPreset> rest = await _service.ListAsync(_userId, 2, 10);

        first.Total.Should().Be(ShippedPresets.All.Count + 1);
        first.Items.Should().Equal(ShippedPresets.All.Take(2));
        rest.Items[^1].Name.Should().Be("Mine");
        rest.Items[^1].Kind.Should().Be(PresetKind.Personal);
    }

    [Test]
    public async Task GetAsync_ShippedOrPersonalId_FindsThePreset()
    {
        StoredPreset stored = Stored("Mine");
        _repository.FindAsync(stored.Id, _userId, Arg.Any<CancellationToken>()).Returns(stored);

        (await _service.GetAsync(_userId, "exportify"))!.Name.Should().Be("Exportify (Spotify)");
        (await _service.GetAsync(_userId, stored.Id.ToString()))!.Name.Should().Be("Mine");
        (await _service.GetAsync(_userId, "unknown")).Should().BeNull();
        (await _service.GetAsync(_userId, Guid.CreateVersion7().ToString())).Should().BeNull();
    }

    [Test]
    public void ToPreset_UnknownNamesOfFieldsAndSeparators_AreIgnored()
    {
        StoredPreset stored = Stored("Old");
        stored.Delimiter = "Colon";
        stored.Columns = [new PlaylistImportPresetColumn { Field = "Mood", Name = "m" }];

        PlaylistImportPreset preset = PlaylistImportPresetService.ToPreset(stored);

        preset.Delimiter.Should().BeNull();
        preset.Columns.Single().Field.Should().Be(PlaylistField.Ignore);
    }

    private StoredPreset Stored(string name)
    {
        return new StoredPreset
        {
            Id = Guid.CreateVersion7(),
            UserId = _userId,
            Name = name,
            Json = false,
            Columns = [new PlaylistImportPresetColumn { Field = "Title", Name = "Song" }],
            CreatedAt = _now,
        };
    }
}
