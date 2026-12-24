using System.Text;
using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Core.Playlists.Imports.Tables;
using WaveMP.Core.Playlists.Imports.Uploads;
using WaveMP.Core.Playlists.Options;

namespace WaveMP.Core.Playlists.Tests.Imports.Uploads;

[TestFixture]
public class PlaylistUploadServiceTests
{
    private const string Soundiiz = "title,artist,album,isrc,platform,trackId,duration,addedDate,url\n"
        + "Song A,Band,Album,,deezer,1,157s,,\n"
        + "Song B,Band,Album,,deezer,2,60s,,\n";

    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly PlaylistImportPreset _personal = new(
        "0193f6a0-0000-7000-8000-000000000001",
        "Semicolons without header",
        PresetKind.Personal,
        false,
        TableDelimiter.Semicolon,
        false,
        [new PresetColumn(PlaylistField.Artists, ["1"]), new PresetColumn(PlaylistField.Title, ["2"])],
        []);

    private IPlaylistImportService _imports = null!;
    private IPlaylistImportPresetService _presets = null!;
    private PlaylistOptions _options = null!;
    private PlaylistUploadService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _imports = Substitute.For<IPlaylistImportService>();
        _imports.PreviewAsync(
                Arg.Any<PlaylistFileFormat>(),
                Arg.Any<IReadOnlyList<ImportedPlaylist>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => new PlaylistImportPreview(PlaylistFileStatus.Ok, call.Arg<PlaylistFileFormat>(), []));
        _presets = Substitute.For<IPlaylistImportPresetService>();
        _presets.AllAsync(_userId, Arg.Any<CancellationToken>()).Returns([.. ShippedPresets.All, _personal]);
        _options = new PlaylistOptions { MappingPreviewSongs = 1 };
        TimeProvider timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));
        _service = new PlaylistUploadService(
            new PlaylistUploadStore(timeProvider, Microsoft.Extensions.Options.Options.Create(_options)),
            _imports,
            _presets,
            Microsoft.Extensions.Options.Options.Create(_options));
    }

    [Test]
    public async Task UploadAsync_TableOfAKnownExport_ProposesTheMappingOfItsPreset()
    {
        PlaylistUploadResult result = await Upload(Soundiiz, "Deezer.csv");

        result.Status.Should().Be(PlaylistFileStatus.Ok);
        result.Format.Should().Be(PlaylistFileFormat.Csv);
        PlaylistMappingView view = result.Mapping!;
        view.PresetId.Should().Be("soundiiz");
        view.DetectedPresets.Select(preset => preset.Id).Should().Equal("soundiiz");
        view.Mapping.Take(3).Select(column => column.Field)
            .Should().Equal(PlaylistField.Title, PlaylistField.Artists, PlaylistField.Album);
        view.Samples.Should().ContainSingle().Which.Song.Title.Should().Be("Song A");
        view.SongCount.Should().Be(2);
        view.PlaylistCount.Should().Be(1);
        view.Problems.Should().BeEmpty();
    }

    [Test]
    public async Task UploadAsync_FixedFormat_NeedsNoMapping()
    {
        PlaylistUploadResult result = await Upload("[playlist]\nFile1=a.mp3\n", "a.pls");

        result.Format.Should().Be(PlaylistFileFormat.Pls);
        result.Mapping.Should().BeNull();
        (await _service.MapAsync(_userId, result.Upload!.Id, PlaylistMappingRequest.Proposed)).Status
            .Should().Be(PlaylistUploadStatus.NoTable);
    }

    [TestCase("plain text without any table", "notes.txt", PlaylistFileStatus.Ok)]
    [TestCase("<html/>", "page.html", PlaylistFileStatus.Unrecognized)]
    [TestCase("Title,Artist\n", "header.csv", PlaylistFileStatus.Empty)]
    [TestCase("#EXTM3U\n", "empty.m3u", PlaylistFileStatus.Empty)]
    public async Task UploadAsync_FilesWithoutSongs_AreRefusedButTablesAreKeptForAMapping(
        string text,
        string fileName,
        PlaylistFileStatus status)
    {
        PlaylistUploadResult result = await Upload(text, fileName);

        result.Status.Should().Be(status);
        (result.Upload is not null).Should().Be(status == PlaylistFileStatus.Ok);
    }

    [Test]
    public async Task UploadAsync_MoreRowsThanAnImportTakes_IsTooLarge()
    {
        _options.MaxImportSongs = 1;

        (await Upload(Soundiiz, "a.csv")).Status.Should().Be(PlaylistFileStatus.TooLarge);
    }

    [Test]
    public async Task MapAsync_MappingOfTheUser_IsAppliedAndShowsItsProblems()
    {
        Guid id = (await Upload(Soundiiz, "a.csv")).Upload!.Id;

        PlaylistMappingResult result = await _service.MapAsync(
            _userId,
            id,
            new PlaylistMappingRequest(
                TableOptions.Detect,
                null,
                [new ColumnMapping("2", PlaylistField.Title), new ColumnMapping("3", PlaylistField.Title)]));

        result.View!.PresetId.Should().BeNull();
        result.View.Samples.Single().Song.Title.Should().Be("Band");
        result.View.Problems.Should().Equal(
            new MappingProblem(MappingProblemCode.DuplicateField, PlaylistField.Title));
        (await _service.PreviewAsync(_userId, id, new PlaylistMappingRequest(TableOptions.Detect, null, [])))
            .Preview!.Status.Should().Be(PlaylistFileStatus.InvalidMapping);
    }

    [Test]
    public async Task MapAsync_PresetWithItsSeparatorAndHeader_ReadsTheTableAsThePresetSays()
    {
        Guid id = (await Upload("Band;Song A\nOther;Song B\n", "list.csv")).Upload!.Id;

        PlaylistMappingResult result = await _service.MapAsync(
            _userId,
            id,
            new PlaylistMappingRequest(new TableOptions(TableDelimiter.Comma, true), _personal.Id));

        result.View!.Table.Delimiter.Should().Be(TableDelimiter.Semicolon);
        result.View.Table.HasHeader.Should().BeFalse();
        result.View.PresetId.Should().Be(_personal.Id);
        result.View.SongCount.Should().Be(2);
        result.View.Samples.Single().Song.Should().BeEquivalentTo(new ImportedSong("Song A", ["Band"]));
    }

    [Test]
    public async Task MapAsync_UnknownUploadOrPreset_TellsWhichIsMissing()
    {
        Guid id = (await Upload(Soundiiz, "a.csv")).Upload!.Id;

        (await _service.MapAsync(_userId, Guid.CreateVersion7(), PlaylistMappingRequest.Proposed)).Status
            .Should().Be(PlaylistUploadStatus.NotFound);
        (await _service.MapAsync(Guid.CreateVersion7(), id, PlaylistMappingRequest.Proposed)).Status
            .Should().Be(PlaylistUploadStatus.NotFound);
        (await _service.MapAsync(_userId, id, new PlaylistMappingRequest(TableOptions.Detect, "unknown"))).Status
            .Should().Be(PlaylistUploadStatus.PresetNotFound);
    }

    [Test]
    public async Task PreviewAsync_Table_PreviewsThePlaylistsOfTheMapping()
    {
        Guid id = (await Upload(Soundiiz, "Deezer.csv")).Upload!.Id;

        PlaylistUploadPreviewResult result = await _service.PreviewAsync(_userId, id, PlaylistMappingRequest.Proposed);

        result.Preview!.Status.Should().Be(PlaylistFileStatus.Ok);
        await _imports.Received(1).PreviewAsync(
            PlaylistFileFormat.Csv,
            Arg.Is<IReadOnlyList<ImportedPlaylist>>(playlists => playlists.Single().Name == "Deezer"
                && playlists.Single().Songs.Count == 2
                && playlists.Single().Songs[0].Duration == TimeSpan.FromSeconds(157)),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task PreviewAsync_FixedFormat_IgnoresTheMapping()
    {
        Guid id = (await Upload("[playlist]\nFile1=Band - Song.mp3\n", "a.pls")).Upload!.Id;

        await _service.PreviewAsync(
            _userId,
            id,
            new PlaylistMappingRequest(TableOptions.Detect, null, [new ColumnMapping("1", PlaylistField.Album)]));

        await _imports.Received(1).PreviewAsync(
            PlaylistFileFormat.Pls,
            Arg.Is<IReadOnlyList<ImportedPlaylist>>(playlists => playlists.Single().Songs.Single().Title == "Song"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SavePresetAsync_TableWithHeader_SavesTheMappedColumnsByName()
    {
        _presets.CreateAsync(
                default,
                default,
                default,
                default,
                default,
                default!,
                default)
            .ReturnsForAnyArgs(PresetCreateResult.Of(PresetCreateStatus.Created));
        Guid id = (await Upload("Song;Band;Id\nA;B;1\n", "a.csv")).Upload!.Id;

        await _service.SavePresetAsync(
            _userId,
            id,
            "Mine",
            new PlaylistMappingRequest(
                TableOptions.Detect,
                null,
                [new ColumnMapping("1", PlaylistField.Title), new ColumnMapping("2", PlaylistField.Artists)]));

        await _presets.Received(1).CreateAsync(
            _userId,
            "Mine",
            false,
            TableDelimiter.Semicolon,
            true,
            Arg.Is<IReadOnlyList<PresetColumn>>(columns => columns.Count == 2
                && columns[0].Field == PlaylistField.Title
                && columns[0].Names.Single() == "Song"
                && columns[1].Names.Single() == "Band"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SavePresetAsync_TableWithoutHeader_SavesTheColumnsByNumber()
    {
        Guid id = (await Upload("x;y\nA;B\n", "a.csv")).Upload!.Id;

        await _service.SavePresetAsync(
            _userId,
            id,
            "Mine",
            new PlaylistMappingRequest(
                new TableOptions(null, false),
                null,
                [new ColumnMapping("2", PlaylistField.Title)]));

        await _presets.Received(1).CreateAsync(
            _userId,
            "Mine",
            false,
            TableDelimiter.Semicolon,
            false,
            Arg.Is<IReadOnlyList<PresetColumn>>(columns => columns.Single().Names.Single() == "2"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SavePresetAsync_MissingUploadOrFixedFormat_IsRefused()
    {
        Guid pls = (await Upload("[playlist]\nFile1=a.mp3\n", "a.pls")).Upload!.Id;

        (await _service.SavePresetAsync(_userId, Guid.CreateVersion7(), "x", PlaylistMappingRequest.Proposed))
            .Status.Should().Be(PresetCreateStatus.UploadNotFound);
        (await _service.SavePresetAsync(_userId, pls, "x", PlaylistMappingRequest.Proposed))
            .Status.Should().Be(PresetCreateStatus.NoTable);
    }

    [Test]
    public async Task GetAsyncAndRemove_KeptUpload_IsFoundUntilItIsRemoved()
    {
        Guid id = (await Upload(Soundiiz, "a.csv")).Upload!.Id;

        (await _service.GetAsync(_userId, id))!.Mapping!.PresetId.Should().Be("soundiiz");
        _service.Remove(_userId, id).Should().BeTrue();
        (await _service.GetAsync(_userId, id)).Should().BeNull();
        _service.Remove(_userId, id).Should().BeFalse();
    }

    private Task<PlaylistUploadResult> Upload(string text, string fileName)
    {
        return _service.UploadAsync(_userId, Encoding.UTF8.GetBytes(text), fileName);
    }
}
