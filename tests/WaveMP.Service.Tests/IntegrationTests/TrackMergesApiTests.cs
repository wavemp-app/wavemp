using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// Merges songs and splits a song with synthetic media made by ffmpeg: an audio file and a video with another file
/// name become one song with the plays, ratings and playlist entries of both, of duplicates of the same kind the best
/// file stays and the other goes into the trash, and a split song is remembered as "not the same song". Each test
/// works on songs of its own; the file watcher is off.
/// </summary>
[TestFixture]
[Category("Integration")]
public class TrackMergesApiTests
{
    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _listener = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await AudioAsync("Band/Album/Merge Me.mp3", AudioFormat.Mp3, "Merge Me");
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Album/Merge Me.jpg"), 60, 60);
        await VideoAsync("Band/Videos/Merge Me (Official Video).mkv", "Merge Me");
        await AudioAsync("Band/Twin A/Twin.mp3", AudioFormat.Mp3, "Twin", bitrateKbps: 96);
        await AudioAsync("Band/Twin B/Twin.flac", AudioFormat.Flac, "Twin");
        await AudioAsync("Band/Split/Split.mp3", AudioFormat.Mp3, "Split");
        await VideoAsync("Band/Split/Split.mkv", "Split");
        await AudioAsync("Band/Mark A/Mark Me.mp3", AudioFormat.Mp3, "Mark Me");
        await AudioAsync("Band/Mark B/Mark Me.opus", AudioFormat.Opus, "Mark Me");

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_track_merges",
            freshDatabase: true,
            mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        _listener = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(user.Id)).Token);

        HttpResponseMessage settings = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/library",
            """{ "fileWatcherEnabled": false }""");
        settings.StatusCode.Should().Be(HttpStatusCode.OK, await settings.Content.ReadAsStringAsync());
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _listener?.Dispose();
        _admin?.Dispose();
        _anonymous?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _media.Dispose();
    }

    private static IEnumerable<TestCaseData> Endpoints()
    {
        string path = $"/api/v1/tracks/{Guid.NewGuid()}";
        string other = Guid.NewGuid().ToString();
        string merge = $$"""{"trackIds":["{{Guid.NewGuid()}}","{{Guid.NewGuid()}}"]}""";
        string split = $$"""{"fileIds":["{{Guid.NewGuid()}}"]}""";
        yield return new TestCaseData("GET", $"{path}/duplicates", null).SetArgDisplayNames("ListTrackDuplicates");
        yield return new TestCaseData("GET", $"{path}/distinctions", null).SetArgDisplayNames("ListTrackDistinctions");
        yield return new TestCaseData("PUT", $"{path}/distinctions/{other}", null)
            .SetArgDisplayNames("MarkTracksDistinct");
        yield return new TestCaseData("DELETE", $"{path}/distinctions/{other}", null)
            .SetArgDisplayNames("UnmarkTracksDistinct");
        yield return new TestCaseData("POST", "/api/v1/track-merges/preview", merge)
            .SetArgDisplayNames("PreviewTrackMerge");
        yield return new TestCaseData("POST", "/api/v1/track-merges", merge).SetArgDisplayNames("MergeTracks");
        yield return new TestCaseData("POST", $"{path}/splits/preview", split).SetArgDisplayNames("PreviewTrackSplit");
        yield return new TestCaseData("POST", $"{path}/splits", split).SetArgDisplayNames("SplitTrack");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_WithoutSession_ReturnUnauthorized(string method, string path, string? body)
    {
        await (await _anonymous.SendJsonAsync(method, path, body))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_AsUser_ReturnForbidden(string method, string path, string? body)
    {
        await (await _listener.SendJsonAsync(method, path, body))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task CreateSession_Admin_MayMergeSongs()
    {
        ProfileDto admin = await _anonymous.GetBuiltInAdminAsync();

        (await _anonymous.CreateSessionAsync(admin.Id)).Session.Permissions.Should().Contain(PermissionDto.MergeSongs);
    }

    [Test]
    public async Task MergeTracks_AudioAndVideoWithDifferentNames_BecomeOneSongWithTheDataOfBoth()
    {
        TrackDto audio = await TrackAsync("Merge Me", video: false);
        TrackDto video = await TrackAsync("Merge Me", video: true);
        await RateAsync(audio.Id, 4);
        Guid playlistId = await AddToPlaylistAsync(audio.Id);
        await FavoriteAsync(audio.Id);
        string body = $$"""{"trackIds":["{{audio.Id}}","{{video.Id}}"]}""";

        TrackMergeDto preview = await PostAsync<TrackMergeDto>("/api/v1/track-merges/preview", body);

        (preview.TrackId, preview.Kind, preview.DirectoryPath, preview.BaseName).Should().Be(
            (video.Id, TrackMergeKindDto.AudioAndVideo, "Band/Videos", "Merge Me (Official Video)"));
        preview.Tracks.Select(track => (track.TrackId, track.Stays))
            .Should().Equal((video.Id, true), (audio.Id, false));
        preview.Files.Select(file => (file.RelativePath, file.Action, file.NewRelativePath)).Should().BeEquivalentTo(
        [
            ("Band/Videos/Merge Me (Official Video).mkv", TrackMergeFileActionDto.Keep,
                "Band/Videos/Merge Me (Official Video).mkv"),
            ("Band/Album/Merge Me.mp3", TrackMergeFileActionDto.Move, "Band/Videos/Merge Me (Official Video).mp3"),
            ("Band/Album/Merge Me.jpg", TrackMergeFileActionDto.Move, "Band/Videos/Merge Me (Official Video).jpg"),
        ]);
        (preview.MovedRatingCount, preview.MovedPlaylistEntryCount, preview.MovedFavoriteCount)
            .Should().Be((1, 1, 1));
        File.Exists(_media.Combine("Band/Album/Merge Me.mp3")).Should().BeTrue();

        TrackMergeDto merged = await PostAsync<TrackMergeDto>("/api/v1/track-merges", body);

        merged.Should().BeEquivalentTo(preview);
        File.Exists(_media.Combine("Band/Videos/Merge Me (Official Video).mp3")).Should().BeTrue();
        File.Exists(_media.Combine("Band/Videos/Merge Me (Official Video).jpg")).Should().BeTrue();
        Directory.Exists(_media.Combine("Band/Album")).Should().BeFalse();
        await (await _admin.GetAsync($"/api/v1/tracks/{audio.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
        TrackDto song = await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{video.Id}");
        (song.HasAudio, song.HasVideo, song.Rating, song.IsFavorite).Should().Be((true, true, 4, true));
        (await PlaylistTrackIdsAsync(playlistId)).Should().Equal(video.Id);
        (await FilesAsync(video.Id)).Select(file => file.FileName).Should().BeEquivalentTo(
            "Merge Me (Official Video).mkv",
            "Merge Me (Official Video).mp3",
            "Merge Me (Official Video).jpg");
    }

    [Test]
    public async Task MergeTracks_DuplicatesOfTheSameKind_KeepTheBestFileAndPutTheOtherIntoTheTrash()
    {
        TrackDto low = await TrackAsync("Twin", directory: "Band/Twin A");
        TrackDto high = await TrackAsync("Twin", directory: "Band/Twin B");

        PageDto<TrackDuplicateDto> duplicates =
            await _admin.GetJsonAsync<PageDto<TrackDuplicateDto>>($"/api/v1/tracks/{low.Id}/duplicates");

        duplicates.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            TrackId = high.Id,
            MergeKind = TrackMergeKindDto.SameKind,
            DirectoryPath = "Band/Twin B",
        });
        PageDto<TrackReviewDto> inbox = await _admin.GetJsonAsync<PageDto<TrackReviewDto>>(
            "/api/v1/track-reviews?possibleDuplicates=true&limit=100");
        inbox.Items.Select(item => item.TrackId).Should().Contain([low.Id, high.Id]);

        TrackMergeDto merged = await PostAsync<TrackMergeDto>(
            "/api/v1/track-merges",
            $$"""{"trackIds":["{{low.Id}}","{{high.Id}}"]}""");

        (merged.TrackId, merged.Kind).Should().Be((high.Id, TrackMergeKindDto.SameKind));
        File.Exists(_media.Combine("Band/Twin A/Twin.mp3")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Twin B/Twin.flac")).Should().BeTrue();
        TrashedFileDto trashed = (await TrashedAsync()).Should()
            .ContainSingle(file => file.OriginalPath == "Band/Twin A/Twin.mp3").Subject;
        trashed.Reason.Should().Be(TrashReasonDto.Merged);
        await (await _admin.GetAsync($"/api/v1/tracks/{low.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
    }

    [Test]
    public async Task SplitTrack_VideoFromAudio_MakesANewSongAndRemembersThePair()
    {
        TrackDto track = await TrackAsync("Split");
        await RateAsync(track.Id, 5);
        MediaFileDto mkv = (await FilesAsync(track.Id)).Single(file => file.FileName == "Split.mkv");
        string body = $$"""{"fileIds":["{{mkv.Id}}"]}""";

        TrackSplitDto preview = await PostAsync<TrackSplitDto>($"/api/v1/tracks/{track.Id}/splits/preview", body);

        (preview.BaseName, preview.ProposedBaseName, preview.NewTrackId)
            .Should().Be(("Split (Video)", "Split (Video)", (Guid?)null));
        preview.Files.Single(file => file.Id == mkv.Id).Should().BeEquivalentTo(new
        {
            MovesToNewTrack = true,
            NewRelativePath = "Band/Split/Split (Video).mkv",
        });

        HttpResponseMessage response = await _admin.SendJsonAsync("POST", $"/api/v1/tracks/{track.Id}/splits", body);

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        TrackSplitDto split = (await response.Content.ReadFromJsonAsync<TrackSplitDto>(
            HttpClientExtensions.JsonOptions))!;
        Guid newTrackId = split.NewTrackId!.Value;
        response.Headers.Location!.ToString().Should().EndWith($"/api/v1/tracks/{newTrackId}");
        File.Exists(_media.Combine("Band/Split/Split (Video).mkv")).Should().BeTrue();
        File.Exists(_media.Combine("Band/Split/Split.mkv")).Should().BeFalse();
        TrackDto original = await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{track.Id}");
        (original.HasAudio, original.HasVideo, original.Rating).Should().Be((true, false, 5));
        TrackDto created = await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{newTrackId}");
        (created.HasAudio, created.HasVideo, created.Rating).Should().Be((false, true, 0));
        (await FilesAsync(newTrackId)).Select(file => file.FileName).Should().Equal("Split (Video).mkv");

        PageDto<TrackDistinctionDto> distinctions = await _admin.GetJsonAsync<PageDto<TrackDistinctionDto>>(
            $"/api/v1/tracks/{track.Id}/distinctions");
        distinctions.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            TrackId = newTrackId,
            Origin = TrackDistinctionOriginDto.Split,
        });
        (await _admin.GetJsonAsync<PageDto<TrackDuplicateDto>>($"/api/v1/tracks/{track.Id}/duplicates")).Items
            .Should().NotContain(duplicate => duplicate.TrackId == newTrackId);
    }

    [Test]
    public async Task MarkTracksDistinct_Duplicates_HidesTheSuggestionUntilTheMarkIsTakenBack()
    {
        TrackDto first = await TrackAsync("Mark Me", directory: "Band/Mark A");
        TrackDto second = await TrackAsync("Mark Me", directory: "Band/Mark B");
        string pair = $"/api/v1/tracks/{first.Id}/distinctions/{second.Id}";
        (await DuplicateIdsAsync(first.Id)).Should().Equal(second.Id);

        (await _admin.PutAsync(pair, null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _admin.PutAsync(pair, null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await DuplicateIdsAsync(first.Id)).Should().BeEmpty();
        (await DuplicateIdsAsync(second.Id)).Should().BeEmpty();
        (await _admin.GetJsonAsync<PageDto<TrackReviewDto>>("/api/v1/track-reviews?possibleDuplicates=true&limit=100"))
            .Items.Should().NotContain(item => item.TrackId == first.Id || item.TrackId == second.Id);
        (await _admin.GetJsonAsync<PageDto<TrackDistinctionDto>>($"/api/v1/tracks/{second.Id}/distinctions"))
            .Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                TrackId = first.Id,
                Origin = TrackDistinctionOriginDto.Dismissed,
            });

        (await _admin.DeleteAsync($"/api/v1/tracks/{second.Id}/distinctions/{first.Id}"))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await DuplicateIdsAsync(first.Id)).Should().Equal(second.Id);
        await (await _admin.DeleteAsync(pair))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.distinction_not_found");
    }

    [Test]
    public async Task MarkTracksDistinct_SameTrack_ReturnsTheErrorOfTheField()
    {
        TrackDto track = await TrackAsync("Mark Me", directory: "Band/Mark A");

        ValidationErrorDto error = (await (await _admin.PutAsync(
                $"/api/v1/tracks/{track.Id}/distinctions/{track.Id}",
                null)).ShouldBeValidationProblemAsync())
            .Should().ContainSingle().Subject;

        (error.Field, error.Code).Should().Be(("otherId", ValidationErrorCodeDto.InvalidValue));
    }

    [Test]
    public async Task MergeTracks_OneTrack_ReturnsTheErrorOfTheField()
    {
        ValidationErrorDto error = (await (await _admin.SendJsonAsync(
                "POST",
                "/api/v1/track-merges",
                $$"""{"trackIds":["{{Guid.NewGuid()}}"]}""")).ShouldBeValidationProblemAsync())
            .Should().ContainSingle().Subject;

        (error.Field, error.Code).Should().Be(("trackIds", ValidationErrorCodeDto.MinItems));
    }

    [Test]
    public async Task MergeTracks_UnknownTrack_ReturnsNotFound()
    {
        TrackDto track = await TrackAsync("Mark Me", directory: "Band/Mark A");

        await (await _admin.SendJsonAsync(
                "POST",
                "/api/v1/track-merges/preview",
                $$"""{"trackIds":["{{track.Id}}","{{Guid.NewGuid()}}"]}"""))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
    }

    [Test]
    public async Task SplitTrack_TheOnlyAudioFile_ReturnsConflict()
    {
        TrackDto track = await TrackAsync("Mark Me", directory: "Band/Mark A");
        MediaFileDto audio = (await FilesAsync(track.Id)).Single();

        await (await _admin.SendJsonAsync(
                "POST",
                $"/api/v1/tracks/{track.Id}/splits/preview",
                $$"""{"fileIds":["{{audio.Id}}"]}"""))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "track.split_needs_media");
    }

    private async Task AudioAsync(string path, AudioFormat format, string title, int? bitrateKbps = null)
    {
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine(path),
            format,
            new TestTags { Artist = "Band", AlbumArtist = "Band", Album = "Album", Title = title },
            bitrateKbps);
    }

    private async Task VideoAsync(string path, string title)
    {
        await TestMediaGenerator.CreateVideoAsync(
            _media.Combine(path),
            VideoFormat.Mkv,
            160,
            120,
            new TestTags { Artist = "Band", Title = title });
    }

    private async Task<TrackDto> TrackAsync(string title, bool? video = null, string? directory = null)
    {
        PageDto<TrackReviewDto> reviews = await _admin.GetJsonAsync<PageDto<TrackReviewDto>>(
            "/api/v1/track-reviews?limit=100");
        TrackReviewDto review = reviews.Items.Single(item => item.Title == title
            && (video is null || item.HasVideo == video)
            && (directory is null || item.DirectoryPath == directory));
        return await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{review.TrackId}");
    }

    private async Task<IReadOnlyList<Guid>> DuplicateIdsAsync(Guid trackId)
    {
        PageDto<TrackDuplicateDto> page =
            await _admin.GetJsonAsync<PageDto<TrackDuplicateDto>>($"/api/v1/tracks/{trackId}/duplicates");
        return [.. page.Items.Select(item => item.TrackId)];
    }

    private async Task<IReadOnlyList<MediaFileDto>> FilesAsync(Guid trackId)
    {
        return (await _admin.GetJsonAsync<PageDto<MediaFileDto>>($"/api/v1/tracks/{trackId}/files?limit=100")).Items;
    }

    private async Task<T> PostAsync<T>(string path, string body)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync("POST", path, body);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(HttpClientExtensions.JsonOptions))!;
    }

    private async Task RateAsync(Guid trackId, int rating)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "PUT",
            $"/api/v1/tracks/{trackId}/rating",
            $$"""{"rating":{{rating}}}""");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private async Task FavoriteAsync(Guid trackId)
    {
        HttpResponseMessage response = await _admin.PutAsync($"/api/v1/me/favorites/tracks/{trackId}", null);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
    }

    private async Task<Guid> AddToPlaylistAsync(Guid trackId)
    {
        HttpResponseMessage created = await _admin.SendJsonAsync(
            "POST",
            "/api/v1/me/playlists",
            $$"""{"name":"Mix {{HttpClientExtensions.Unique()}}"}""");
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        PlaylistDto playlist =
            (await created.Content.ReadFromJsonAsync<PlaylistDto>(HttpClientExtensions.JsonOptions))!;
        HttpResponseMessage added = await _admin.SendJsonAsync(
            "POST",
            $"/api/v1/me/playlists/{playlist.Id}/tracks",
            $$"""{"trackIds":["{{trackId}}"]}""");
        added.StatusCode.Should().Be(HttpStatusCode.Created, await added.Content.ReadAsStringAsync());
        return playlist.Id;
    }

    private async Task<IReadOnlyList<Guid?>> PlaylistTrackIdsAsync(Guid playlistId)
    {
        PageDto<PlaylistEntryDto> entries = await _admin.GetJsonAsync<PageDto<PlaylistEntryDto>>(
            $"/api/v1/me/playlists/{playlistId}/tracks?limit=100");
        return [.. entries.Items.Select(entry => entry.Track?.Id)];
    }

    private async Task<IReadOnlyList<TrashedFileDto>> TrashedAsync()
    {
        return (await _admin.GetJsonAsync<PageDto<TrashedFileDto>>("/api/v1/trash/files?limit=100")).Items;
    }
}
