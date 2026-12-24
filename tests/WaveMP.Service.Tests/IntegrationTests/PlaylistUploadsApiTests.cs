using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The general playlist import through the API: a file is uploaded once, a table is mapped with a live preview, the
/// import preview finds the songs of the library, and a mapping is saved as a personal preset.
/// </summary>
[TestFixture]
[Category("Integration")]
public class PlaylistUploadsApiTests
{
    private const string UploadsPath = "/api/v1/me/playlist-uploads";
    private const string PresetsPath = "/api/v1/me/playlist-import-presets";

    // The column layout of the example export of Soundiiz; the rows are synthetic.
    private const string SoundiizExport = "title,artist,album,isrc,platform,trackId,duration,addedDate,url\n"
        + "First,Alpha,One,,deezer,1,1s,,\n"
        + "Missing Song,Nobody,,,deezer,2,200s,,\n";

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _listener = null!;
    private HttpClient _other = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Alpha/One/First.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = "First", Artist = "Alpha", Album = "One" });
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_playlist_uploads",
            freshDatabase: true,
            mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto listener = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        _listener = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(listener.Id)).Token);
        UserDto other = await _admin.CreateUserAsync(new { name = $"Other {HttpClientExtensions.Unique()}" });
        _other = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(other.Id)).Token);
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _other?.Dispose();
        _listener?.Dispose();
        _admin?.Dispose();
        _anonymous?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _media.Dispose();
    }

    [Test]
    public async Task Uploads_WithoutToken_AreRefused()
    {
        (await _anonymous.PostAsync(UploadsPath, Content("x"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _anonymous.GetAsync(PresetsPath)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Upload_ExportOfAKnownTool_ProposesThePresetAndKeepsTheFileForItsProfile()
    {
        HttpResponseMessage response = await _listener.PostAsync(
            UploadsPath + "?fileName=Deezer%20Mix.csv",
            Content(SoundiizExport));

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        PlaylistUploadDto upload = (await response.Content.ReadFromJsonAsync<PlaylistUploadDto>(
            HttpClientExtensions.JsonOptions))!;
        response.Headers.Location!.AbsolutePath.Should().EndWith($"{UploadsPath}/{upload.Id}");
        upload.FileName.Should().Be("Deezer Mix.csv");
        upload.Format.Should().Be(PlaylistFileFormatDto.Csv);
        PlaylistMappingDto mapping = upload.Mapping!;
        mapping.PresetId.Should().Be("soundiiz");
        mapping.DetectedPresets.Select(preset => (preset.Id, preset.Kind))
            .Should().Equal(("soundiiz", PlaylistImportPresetKindDto.Shipped));
        mapping.Delimiter.Should().Be(TableDelimiterDto.Comma);
        mapping.HasHeader.Should().BeTrue();
        mapping.RowCount.Should().Be(2);
        mapping.Columns.Take(3).Select(column => (column.Key, column.Name, column.Field)).Should().Equal(
            ("1", "title", PlaylistFieldDto.Title),
            ("2", "artist", PlaylistFieldDto.Artists),
            ("3", "album", PlaylistFieldDto.Album));
        mapping.Columns[0].Samples.Should().Equal("First", "Missing Song");
        mapping.Songs.Select(song => (song.Title, song.DurationMilliseconds, song.Playlist)).Should().Equal(
            ("First", 1000L, "Deezer Mix"),
            ("Missing Song", 200_000L, "Deezer Mix"));
        (mapping.SongCount, mapping.PlaylistCount, mapping.CanImport).Should().Be((2, 1, true));

        (await _listener.GetJsonAsync<PlaylistUploadDto>($"{UploadsPath}/{upload.Id}")).Mapping!.PresetId
            .Should().Be("soundiiz");
        await (await _other.GetAsync($"{UploadsPath}/{upload.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "playlist.upload_not_found");
    }

    [Test]
    public async Task MappingPreview_MappingOfTheUser_ShowsItsSongsAndProblems()
    {
        PlaylistUploadDto upload = await UploadAsync("Alpha;First;1\n", "list.csv");
        upload.Mapping!.HasHeader.Should().BeFalse();
        upload.Mapping.CanImport.Should().BeFalse();
        upload.Mapping.Problems.Single().Code.Should().Be(MappingProblemCodeDto.TitleRequired);

        PlaylistMappingDto mapping = await MapAsync(upload.Id, new
        {
            hasHeader = false,
            columns = new object[]
            {
                new { column = "1", field = "Artists" },
                new { column = "2", field = "Title" },
                new { column = "3", field = "Title" },
            },
        });

        mapping.Columns.Select(column => column.Field)
            .Should().Equal(PlaylistFieldDto.Artists, PlaylistFieldDto.Title, PlaylistFieldDto.Title);
        mapping.Songs.Single().Should().BeEquivalentTo(new { Title = "First", Artists = new[] { "Alpha" } });
        mapping.Problems.Single().Should().BeEquivalentTo(
            new { Code = MappingProblemCodeDto.DuplicateField, Field = PlaylistFieldDto.Title });
        await (await _listener.PostAsJsonAsync(
                $"{UploadsPath}/{upload.Id}/import-previews",
                new { hasHeader = false, columns = new[] { new { column = "1", field = "Album" } } }))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "playlist.import_mapping_invalid");
    }

    [Test]
    public async Task ImportPreview_MappedTable_FindsTheSongsOfTheLibraryAndImports()
    {
        PlaylistUploadDto upload = await UploadAsync(SoundiizExport, "Deezer.csv");

        HttpResponseMessage response = await _listener.PostAsJsonAsync(
            $"{UploadsPath}/{upload.Id}/import-previews",
            new { presetId = "soundiiz" });

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        PlaylistImportPreviewDto preview = (await response.Content.ReadFromJsonAsync<PlaylistImportPreviewDto>(
            HttpClientExtensions.JsonOptions))!;
        preview.Format.Should().Be(PlaylistFileFormatDto.Csv);
        PreviewedPlaylistDto playlist = preview.Playlists.Single();
        playlist.Name.Should().Be("Deezer");
        playlist.Songs.Select(song => (song.Title, song.Status)).Should().Equal(
            ("First", ImportSongStatusDto.InLibrary),
            ("Missing Song", ImportSongStatusDto.Missing));
        (await _listener.DeleteAsync($"{UploadsPath}/{upload.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await (await _listener.DeleteAsync($"{UploadsPath}/{upload.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "playlist.upload_not_found");
    }

    [Test]
    public async Task Upload_FixedFormat_GoesStraightToTheImportPreview()
    {
        const string Wpl = """
            <?wpl version="1.0"?>
            <smil><head><title>Old Player</title></head>
            <body><seq><media src="..\Music\Alpha\One\First.mp3"/></seq></body></smil>
            """;
        PlaylistUploadDto upload = await UploadAsync(Wpl, "old.wpl");

        upload.Format.Should().Be(PlaylistFileFormatDto.Wpl);
        upload.Mapping.Should().BeNull();
        await (await _listener.PostAsJsonAsync($"{UploadsPath}/{upload.Id}/mapping-previews", new { }))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "playlist.upload_not_a_table");
        HttpResponseMessage response = await _listener.PostAsJsonAsync(
            $"{UploadsPath}/{upload.Id}/import-previews",
            new { });
        PlaylistImportPreviewDto preview = (await response.Content.ReadFromJsonAsync<PlaylistImportPreviewDto>(
            HttpClientExtensions.JsonOptions))!;
        preview.Playlists.Single().Name.Should().Be("Old Player");
        preview.Playlists.Single().Songs.Single().Status.Should().Be(ImportSongStatusDto.InLibrary);
    }

    [Test]
    public async Task Upload_UnreadableOrEmptyFile_ReturnsItsProblem()
    {
        await (await _listener.PostAsync(UploadsPath + "?fileName=a.html", Content("<html/>")))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "playlist.import_unrecognized");
        await (await _listener.PostAsync(UploadsPath + "?fileName=a.csv", Content("Title,Artist\n")))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "playlist.import_empty");
        await (await _listener.PostAsJsonAsync($"{UploadsPath}/{Guid.NewGuid()}/mapping-previews", new { }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "playlist.upload_not_found");
    }

    [Test]
    public async Task MappingPreview_UnknownPresetOrField_IsRefused()
    {
        PlaylistUploadDto upload = await UploadAsync(SoundiizExport, "a.csv");

        await (await _listener.PostAsJsonAsync(
                $"{UploadsPath}/{upload.Id}/mapping-previews",
                new { presetId = "unknown" }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "playlist.import_preset_not_found");
        (await _listener.PostAsJsonAsync(
                $"{UploadsPath}/{upload.Id}/mapping-previews",
                new { columns = new[] { new { column = "1", field = "Mood" } } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Presets_SavedMapping_IsListedDetectedAndDeleted()
    {
        PlaylistUploadDto upload = await UploadAsync("Song;Band;Id\nFirst;Alpha;1\n", "own.csv");
        HttpResponseMessage response = await _listener.PostAsJsonAsync(
            $"{UploadsPath}/{upload.Id}/presets",
            new
            {
                name = " My Tool ",
                mapping = new
                {
                    columns = new[] { new { column = "1", field = "Title" }, new { column = "2", field = "Artists" } },
                },
            });

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        PlaylistImportPresetDto preset = (await response.Content.ReadFromJsonAsync<PlaylistImportPresetDto>(
            HttpClientExtensions.JsonOptions))!;
        response.Headers.Location!.AbsolutePath.Should().EndWith($"{PresetsPath}/{preset.Id}");
        preset.Should().BeEquivalentTo(new
        {
            Name = "My Tool",
            Kind = PlaylistImportPresetKindDto.Personal,
            TableKind = PlaylistTableKindDto.Delimited,
            Delimiter = TableDelimiterDto.Semicolon,
            HasHeader = true,
            Sources = Array.Empty<string>(),
        });
        preset.Columns.Select(column => (column.Field, column.Names.Single()))
            .Should().Equal((PlaylistFieldDto.Title, "Song"), (PlaylistFieldDto.Artists, "Band"));

        PageDto<PlaylistImportPresetDto> page = await _listener.GetJsonAsync<PageDto<PlaylistImportPresetDto>>(
            PresetsPath + "?limit=100");
        page.Items.Select(item => item.Id).Should().Equal("exportify", "soundiiz", "tunemymusic", preset.Id);
        page.Items[0].Sources.Should().NotBeEmpty();
        (await _other.GetJsonAsync<PageDto<PlaylistImportPresetDto>>(PresetsPath)).Total.Should().Be(3);
        (await _listener.GetJsonAsync<PlaylistImportPresetDto>($"{PresetsPath}/exportify")).Name
            .Should().Be("Exportify (Spotify)");

        PlaylistUploadDto again = await UploadAsync("Song;Band;Id\nOther;Beta;2\n", "own.csv");
        again.Mapping!.PresetId.Should().Be(preset.Id);
        again.Mapping.Songs.Single().Artists.Should().Equal("Beta");

        await (await _other.DeleteAsync($"{PresetsPath}/{preset.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "playlist.import_preset_not_found");
        (await _listener.DeleteAsync($"{PresetsPath}/{preset.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await (await _listener.GetAsync($"{PresetsPath}/{preset.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "playlist.import_preset_not_found");
    }

    [Test]
    public async Task SavePreset_WithoutNameOrTitle_IsRefused()
    {
        PlaylistUploadDto upload = await UploadAsync("Song;Band\nFirst;Alpha\n", "own.csv");

        (await (await _listener.PostAsJsonAsync(
                    $"{UploadsPath}/{upload.Id}/presets",
                    new { name = " ", mapping = new { } }))
                .ShouldBeValidationProblemAsync())
            .Should().ContainSingle(error => error.Field == "name" && error.Code == ValidationErrorCodeDto.Required);
        (await (await _listener.PostAsJsonAsync(
                    $"{UploadsPath}/{upload.Id}/presets",
                    new { name = "x", mapping = new { columns = new[] { new { column = "2", field = "Artists" } } } }))
                .ShouldBeValidationProblemAsync())
            .Should().ContainSingle(error => error.Field == "mapping.columns"
                && error.Code == ValidationErrorCodeDto.Required);
    }

    private async Task<PlaylistUploadDto> UploadAsync(string text, string fileName)
    {
        HttpResponseMessage response = await _listener.PostAsync(
            $"{UploadsPath}?fileName={Uri.EscapeDataString(fileName)}",
            Content(text));
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PlaylistUploadDto>(HttpClientExtensions.JsonOptions))!;
    }

    private async Task<PlaylistMappingDto> MapAsync(Guid id, object request)
    {
        HttpResponseMessage response = await _listener.PostAsJsonAsync(
            $"{UploadsPath}/{id}/mapping-previews",
            request);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PlaylistMappingDto>(HttpClientExtensions.JsonOptions))!;
    }

    private static ByteArrayContent Content(string text)
    {
        ByteArrayContent content = new(Encoding.UTF8.GetBytes(text));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return content;
    }
}
