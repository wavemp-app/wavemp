using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.Organizing.Automatic;
using WaveMP.Core.Organizing.Files;
using WaveMP.Core.Organizing.Jobs;
using WaveMP.Core.Organizing.Operations;
using WaveMP.Core.Organizing.OwnAlbums;
using WaveMP.Core.Organizing.Previews;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Core.Streaming.Usages;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Organizing.Tests.Databases;

/// <summary>
/// Automatic organizing on synthetic media in a temporary folder: songs changed in WaveMP wait in a queue in the
/// database and move to the place of the layout template after a short delay, never while they are in use, never over
/// a conflict, and every move can be undone like a run the admin confirmed.
/// </summary>
[TestFixture]
public sealed class AutoOrganizeDatabaseTests : OrganizingDatabaseTestBase
{
    private static readonly TestTags _record = new() { Artist = "Band", AlbumArtist = "Band", Album = "Record" };

    private readonly Dictionary<Guid, TrackUsageKind> _inUse = [];

    protected override string DatabaseName => "wavemp_tests_organizing_automatic";

    protected override IDictionary<string, string?> ExtraSettings { get; } = new Dictionary<string, string?>
    {
        ["Organizing:AutomaticDelay"] = "00:00:05",
        ["Organizing:AutomaticRetryInterval"] = "00:00:10",
    };

    [SetUp]
    public void SetUpUsages()
    {
        _inUse.Clear();
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        ITrackUsageService usages = Substitute.For<ITrackUsageService>();
        usages.GetUsagesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => (IReadOnlyDictionary<Guid, TrackUsageKind>)call.Arg<IReadOnlyCollection<Guid>>()
                .Where(_inUse.ContainsKey)
                .ToDictionary(trackId => trackId, trackId => _inUse[trackId]));
        services.AddSingleton(usages);
    }

    [Test]
    public async Task While_the_setting_is_off_nothing_is_queued_and_nothing_moves()
    {
        Guid trackId = await MessySongAsync();
        IReadOnlyList<string> before = Snapshot();

        (await EnqueueAsync(trackId, AutoOrganizeTrigger.MetadataEdit)).Should().Be(0);
        Now += TimeSpan.FromMinutes(1);
        AutoOrganizeRound round = await ProcessAsync();

        round.Should().Be(AutoOrganizeRound.Idle(null));
        (await QueueAsync()).Should().BeEmpty();
        Snapshot().Should().Equal(before);
        (await AutomaticOperationsAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task A_queued_song_moves_with_all_its_files_after_the_delay_as_an_automatic_operation()
    {
        Guid trackId = await MessySongAsync(withVideo: true);
        await SetAutomaticAsync(true);

        (await EnqueueAsync(trackId, AutoOrganizeTrigger.MetadataEdit)).Should().Be(1);
        AutoOrganizeQueueItem queued = (await QueueAsync()).Single();
        (queued.Entry.TrackId, queued.Entry.Trigger, queued.Wait, queued.Entry.DirectoryPath)
            .Should().Be((trackId, AutoOrganizeTrigger.MetadataEdit, AutoOrganizeWait.Delay, "Messy"));
        queued.Entry.DueAt.Should().Be(Now + TimeSpan.FromSeconds(5));
        (await ProcessAsync()).NextRunAt.Should().Be(Now + TimeSpan.FromSeconds(5), "nothing is due yet");
        File.Exists(Media.Combine("Messy/one.mp3")).Should().BeTrue();

        Now += TimeSpan.FromSeconds(5);
        (await QueueAsync()).Single().Wait.Should().Be(AutoOrganizeWait.Ready);
        AutoOrganizeRound round = await ProcessAsync();

        (round.Moved, round.Conflicts, round.Waiting, round.NextRunAt).Should().Be((1, 0, 0, (DateTimeOffset?)null));
        File.Exists(Media.Combine("Band/Record/01 One.mp3")).Should().BeTrue();
        File.Exists(Media.Combine("Band/Record/01 One.mkv")).Should().BeTrue("all files of a song move together");
        Directory.Exists(Media.Combine("Messy")).Should().BeFalse();
        (await QueueAsync()).Should().BeEmpty();
        OrganizeOperation operation = (await AutomaticOperationsAsync()).Single();
        (operation.Status, operation.DoneItems, operation.DisplayTitle)
            .Should().Be((OrganizeOperationStatus.Completed, 1, "One"));
        await using WaveMpDbContext db = CreateDbContext();
        Track track = await db.Tracks.SingleAsync();
        (track.Id, track.DirectoryPath, track.BaseName).Should().Be((trackId, "Band/Record", "01 One"));
    }

    [Test]
    public async Task Several_changes_shortly_after_each_other_merge_into_one_move()
    {
        Guid trackId = await MessySongAsync();
        await SetAutomaticAsync(true);
        DateTimeOffset first = Now;

        await EnqueueAsync(trackId, AutoOrganizeTrigger.MetadataEdit);
        Now += TimeSpan.FromSeconds(3);
        await EnqueueAsync(trackId, AutoOrganizeTrigger.Cover);
        Now += TimeSpan.FromSeconds(3);

        AutoOrganizeRound early = await ProcessAsync();
        early.Moved.Should().Be(0, "the delay starts again with every change");
        early.NextRunAt.Should().Be(first + TimeSpan.FromSeconds(8));
        AutoOrganizeQueueItem queued = (await QueueAsync()).Single();
        (queued.Entry.Trigger, queued.Entry.QueuedAt, queued.Entry.ChangedAt)
            .Should().Be((AutoOrganizeTrigger.Cover, first, first + TimeSpan.FromSeconds(3)));

        Now += TimeSpan.FromSeconds(2);
        (await ProcessAsync()).Moved.Should().Be(1);
        (await AutomaticOperationsAsync()).Should().ContainSingle();
        File.Exists(Media.Combine("Band/Record/01 One.mp3")).Should().BeTrue();
    }

    [TestCase(TrackUsageKind.Playing, AutoOrganizeWait.Playing)]
    [TestCase(TrackUsageKind.Streaming, AutoOrganizeWait.Streaming)]
    [TestCase(TrackUsageKind.Transcoding, AutoOrganizeWait.Transcoding)]
    public async Task A_song_in_use_waits_in_the_queue_until_it_is_free(TrackUsageKind usage, AutoOrganizeWait wait)
    {
        Guid trackId = await MessySongAsync();
        await SetAutomaticAsync(true);
        await EnqueueAsync(trackId, AutoOrganizeTrigger.MetadataEdit);
        Now += TimeSpan.FromSeconds(5);
        _inUse[trackId] = usage;

        AutoOrganizeRound round = await ProcessAsync();

        (round.Moved, round.Waiting, round.NextRunAt).Should().Be((0, 1, Now + TimeSpan.FromSeconds(10)));
        File.Exists(Media.Combine("Messy/one.mp3")).Should().BeTrue();
        AutoOrganizeQueueItem queued = (await QueueAsync()).Single();
        (queued.Wait, queued.Entry.CheckedAt).Should().Be((wait, Now));

        _inUse.Clear();
        Now += TimeSpan.FromSeconds(10);
        (await ProcessAsync()).Moved.Should().Be(1);
        File.Exists(Media.Combine("Band/Record/01 One.mp3")).Should().BeTrue();
        (await QueueAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task A_song_of_a_media_folder_that_cannot_be_written_waits()
    {
        Guid trackId = await MessySongAsync();
        await SetAutomaticAsync(true);
        await EnqueueAsync(trackId, AutoOrganizeTrigger.MetadataEdit);
        Now += TimeSpan.FromSeconds(5);
        WriteProbe.Probe(Arg.Any<string>()).Returns(MediaFolderState.ReadOnly);

        (await ProcessAsync()).Waiting.Should().Be(1);

        (await QueueAsync()).Single().Wait.Should().Be(AutoOrganizeWait.MediaReadOnly);
        File.Exists(Media.Combine("Messy/one.mp3")).Should().BeTrue();
    }

    [Test]
    public async Task The_queue_survives_a_restart_and_moves_afterwards()
    {
        Guid trackId = await MessySongAsync();
        await SetAutomaticAsync(true);
        await EnqueueAsync(trackId, AutoOrganizeTrigger.Review);

        await RestartAsync();

        AutoOrganizeQueueItem queued = (await QueueAsync()).Single();
        (queued.Entry.TrackId, queued.Entry.Trigger).Should().Be((trackId, AutoOrganizeTrigger.Review));
        Now += TimeSpan.FromSeconds(5);
        (await ProcessAsync()).Moved.Should().Be(1);
        File.Exists(Media.Combine("Band/Record/01 One.mp3")).Should().BeTrue();
    }

    [Test]
    public async Task Switching_off_stops_new_moves_and_keeps_the_queue_until_it_is_on_again_or_cleared()
    {
        Guid one = await MessySongAsync();
        await AudioAsync("Messy/two.mp3", _record with { Title = "Two", Track = "2" });
        await ScanAsync();
        Guid two = await TrackIdAsync("Two");
        await SetAutomaticAsync(true);
        await EnqueueAsync(one, AutoOrganizeTrigger.MetadataEdit);
        await EnqueueAsync(two, AutoOrganizeTrigger.MetadataEdit);
        Now += TimeSpan.FromSeconds(5);

        await SetAutomaticAsync(false);
        (await ProcessAsync()).Moved.Should().Be(0);
        (await EnqueueAsync(one, AutoOrganizeTrigger.Cover)).Should().Be(0, "nothing new is queued while it is off");
        IReadOnlyList<AutoOrganizeQueueItem> queued = await QueueAsync();
        queued.Select(item => (item.Entry.TrackId, item.Entry.Trigger, item.Wait)).Should().BeEquivalentTo(
        [
            (one, AutoOrganizeTrigger.MetadataEdit, AutoOrganizeWait.Disabled),
            (two, AutoOrganizeTrigger.MetadataEdit, AutoOrganizeWait.Disabled),
        ]);
        File.Exists(Media.Combine("Messy/one.mp3")).Should().BeTrue();

        await SetAutomaticAsync(true);
        (await ProcessAsync()).Moved.Should().Be(2);
        (await QueueAsync()).Should().BeEmpty();

        await EnqueueAsync(one, AutoOrganizeTrigger.MetadataEdit);
        (await InScopeAsync(services => services.GetRequiredService<IAutoOrganizeService>().ClearAsync()))
            .Should().Be(1);
        (await QueueAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task A_new_layout_template_moves_nothing_on_its_own()
    {
        await MessySongAsync();
        await SetAutomaticAsync(true);
        IReadOnlyList<string> before = Snapshot();

        OrganizingSettingsResult result = await InScopeAsync(services =>
            services.GetRequiredService<IOrganizingSettingsService>()
                .UpdateAsync(new UpdateOrganizingSettingsCommand("{Artist} - {Title}")));
        result.IsSuccess.Should().BeTrue();
        Now += TimeSpan.FromMinutes(1);
        await ProcessAsync();

        (await QueueAsync()).Should().BeEmpty();
        Snapshot().Should().Equal(before);
    }

    [Test]
    public async Task A_conflict_leaves_the_song_where_it_is_and_lists_it_until_it_moved()
    {
        Guid trackId = await MessySongAsync();
        await SetAutomaticAsync(true);
        Directory.CreateDirectory(Media.Combine("Band/Record"));
        await File.WriteAllTextAsync(Media.Combine("Band/Record/01 One.mp3"), "another file");
        await EnqueueAsync(trackId, AutoOrganizeTrigger.MetadataEdit);
        Now += TimeSpan.FromSeconds(5);

        AutoOrganizeRound round = await ProcessAsync();

        (round.Moved, round.Conflicts).Should().Be((0, 1));
        File.Exists(Media.Combine("Messy/one.mp3")).Should().BeTrue();
        (await File.ReadAllTextAsync(Media.Combine("Band/Record/01 One.mp3"))).Should().Be("another file");
        (await QueueAsync()).Should().BeEmpty("a conflict is never solved automatically");
        (await AutomaticOperationsAsync()).Should().BeEmpty();
        LibraryIssue issue = (await IssuesAsync()).Single();
        (issue.Type, issue.TrackId, issue.OrganizeConflict)
            .Should().Be((LibraryIssueType.OrganizeConflict, trackId, OrganizeConflict.TargetExists));

        // The library check replaces the problems it finds; it keeps those of automatic organizing.
        await InScopeAsync(async services =>
        {
            await services.GetRequiredService<ILibraryIssueRepository>().ReplaceAsync([], 1, Now);
            return true;
        });
        (await IssuesAsync()).Should().ContainSingle(item => item.Type == LibraryIssueType.OrganizeConflict);

        File.Delete(Media.Combine("Band/Record/01 One.mp3"));
        await EnqueueAsync(trackId, AutoOrganizeTrigger.MetadataEdit);
        Now += TimeSpan.FromSeconds(5);
        (await ProcessAsync()).Moved.Should().Be(1);
        File.Exists(Media.Combine("Band/Record/01 One.mp3")).Should().BeTrue();
        (await IssuesAsync()).Should().BeEmpty("the conflict is gone once the song moved");
    }

    [Test]
    public async Task A_song_in_place_leaves_the_queue_without_an_operation_and_its_conflict_is_solved()
    {
        await AudioAsync("Band/Record/01 One.mp3", _record with { Title = "One", Track = "1" });
        await ScanAsync();
        Guid trackId = await TrackIdAsync("One");
        await SetAutomaticAsync(true);
        await InScopeAsync(async services =>
        {
            await services.GetRequiredService<IAutoOrganizeRepository>().RecordConflictsAsync(
                new Dictionary<Guid, OrganizeConflict> { [trackId] = OrganizeConflict.TargetExists },
                Now);
            return true;
        });
        await EnqueueAsync(trackId, AutoOrganizeTrigger.MetadataEdit);
        Now += TimeSpan.FromSeconds(5);

        AutoOrganizeRound round = await ProcessAsync();

        (round.Moved, round.Unchanged).Should().Be((0, 1));
        (await QueueAsync()).Should().BeEmpty();
        (await AutomaticOperationsAsync()).Should().BeEmpty();
        (await IssuesAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task An_automatic_move_can_be_undone()
    {
        Guid trackId = await MessySongAsync();
        await SetAutomaticAsync(true);
        byte[] content = await File.ReadAllBytesAsync(Media.Combine("Messy/one.mp3"));
        await EnqueueAsync(trackId, AutoOrganizeTrigger.MetadataEdit);
        Now += TimeSpan.FromSeconds(5);
        (await ProcessAsync()).Moved.Should().Be(1);
        OrganizeOperation automatic = (await AutomaticOperationsAsync()).Single();

        OrganizePreviewResult undo = await InScopeAsync(services =>
            services.GetRequiredService<IOrganizePreviewService>().PreviewUndoAsync(automatic.Id, null));
        undo.Status.Should().Be(OrganizePreviewStatus.Created);
        OrganizeApplyResult applied = await InScopeAsync(services =>
            services.GetRequiredService<IOrganizeService>().ApplyAsync(undo.Operation!.Id, false));
        applied.Status.Should().Be(OrganizeApplyStatus.Queued);
        (await RunOrganizeJobAsync()).Single().Status.Should().Be(OrganizeOperationStatus.Completed);

        (await File.ReadAllBytesAsync(Media.Combine("Messy/one.mp3"))).Should().Equal(content);
        File.Exists(Media.Combine("Band/Record/01 One.mp3")).Should().BeFalse();
        (await OperationAsync(automatic.Id)).UndoneById.Should().Be(undo.Operation!.Id);
        (await QueueAsync()).Should().BeEmpty("undoing is no change that moves the song again");
    }

    [Test]
    public async Task Songs_of_an_applied_own_album_are_queued_and_leave_the_queue_in_place()
    {
        Guid trackId = await MessySongAsync();
        await SetAutomaticAsync(true);
        Guid album = await InScopeAsync(async services =>
        {
            IOwnAlbumService ownAlbums = services.GetRequiredService<IOwnAlbumService>();
            OwnAlbumResult created = await ownAlbums.CreateAsync(
                new OwnAlbumValues("Mix", "Various", null, null),
                null);
            (await ownAlbums.ReplaceTracksAsync(created.Item!.Album.Id, [trackId])).IsOk.Should().BeTrue();
            return created.Item.Album.Id;
        });
        OrganizePreviewResult preview = await InScopeAsync(services =>
            services.GetRequiredService<IOrganizePreviewService>().PreviewOwnAlbumAsync(album, null));
        (await InScopeAsync(services =>
            services.GetRequiredService<IOrganizeService>().ApplyAsync(preview.Operation!.Id, false)))
            .Status.Should().Be(OrganizeApplyStatus.Queued);
        LibraryOrganizeResult result = (await RunOrganizeJobAsync()).Single();
        result.Status.Should().Be(OrganizeOperationStatus.Completed);

        AutoOrganizeQueueItem queued = (await QueueAsync()).Single();
        (queued.Entry.TrackId, queued.Entry.Trigger).Should().Be((trackId, AutoOrganizeTrigger.OwnAlbum));
        Now += TimeSpan.FromSeconds(5);
        AutoOrganizeRound round = await ProcessAsync();

        (round.Moved, round.Unchanged).Should().Be((0, 1));
        File.Exists(Media.Combine("Various/Mix/01 One.mp3")).Should().BeTrue();
        (await QueueAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task An_album_queues_all_its_songs()
    {
        await MessySongAsync();
        await AudioAsync("Messy/two.mp3", _record with { Title = "Two", Track = "2" });
        await ScanAsync();
        await SetAutomaticAsync(true);
        Guid albumId;
        await using (WaveMpDbContext db = CreateDbContext())
        {
            albumId = await db.Albums.Where(album => album.Title == "Record").Select(album => album.Id).SingleAsync();
        }

        int queued = await InScopeAsync(services =>
            services.GetRequiredService<IAutoOrganizeService>().EnqueueAlbumAsync(albumId, AutoOrganizeTrigger.Cover));

        queued.Should().Be(2);
        (await QueueAsync()).Select(item => item.Entry.Title).Should().BeEquivalentTo("One", "Two");
    }

    [Test]
    public void The_wait_of_a_song_follows_the_setting_the_delay_and_the_stored_reason()
    {
        DateTimeOffset now = Now;
        AutoOrganizeEntryRowFactory row = new(now);

        AutoOrganizeService.WaitOf(row.Due(), enabled: false, now).Should().Be(AutoOrganizeWait.Disabled);
        AutoOrganizeService.WaitOf(row.Later(), enabled: true, now).Should().Be(AutoOrganizeWait.Delay);
        AutoOrganizeService.WaitOf(row.Due(), enabled: true, now).Should().Be(AutoOrganizeWait.Ready);
        AutoOrganizeService.WaitOf(row.Due(AutoOrganizeWaitReason.Busy), enabled: true, now)
            .Should().Be(AutoOrganizeWait.Busy);
        AutoOrganizeService.WaitOf(row.Due(AutoOrganizeWaitReason.TemplateInvalid), enabled: true, now)
            .Should().Be(AutoOrganizeWait.TemplateInvalid);
        AutoOrganizeService.WaitOf(row.Due(AutoOrganizeWaitReason.MediaUnavailable), enabled: true, now)
            .Should().Be(AutoOrganizeWait.MediaUnavailable);
    }

    private async Task<Guid> MessySongAsync(bool withVideo = false)
    {
        await AudioAsync("Messy/one.mp3", _record with { Title = "One", Track = "1" });
        if (withVideo)
        {
            await VideoAsync("Messy/one.mkv");
        }

        await ScanAsync();
        return await TrackIdAsync("One");
    }

    private async Task SetAutomaticAsync(bool enabled)
    {
        OrganizingSettingsResult result = await InScopeAsync(services =>
            services.GetRequiredService<IOrganizingSettingsService>()
                .UpdateAsync(new UpdateOrganizingSettingsCommand(AutomaticOrganizing: enabled)));
        result.IsSuccess.Should().BeTrue();
    }

    private Task<int> EnqueueAsync(Guid trackId, AutoOrganizeTrigger trigger)
    {
        return InScopeAsync(services =>
            services.GetRequiredService<IAutoOrganizeService>().EnqueueAsync([trackId], trigger));
    }

    private Task<AutoOrganizeRound> ProcessAsync()
    {
        return InScopeAsync(services => services.GetRequiredService<AutoOrganizeProcessor>().ProcessAsync());
    }

    private async Task<IReadOnlyList<AutoOrganizeQueueItem>> QueueAsync()
    {
        Page<AutoOrganizeQueueItem> page = await InScopeAsync(services =>
            services.GetRequiredService<IAutoOrganizeService>().ListAsync(0, 100));
        return page.Items;
    }

    private async Task<IReadOnlyList<OrganizeOperation>> AutomaticOperationsAsync()
    {
        await using WaveMpDbContext db = CreateDbContext();
        return await db.OrganizeOperations.AsNoTracking()
            .Where(operation => operation.Kind == OrganizeOperationKind.Automatic)
            .ToListAsync();
    }

    private async Task<IReadOnlyList<LibraryIssue>> IssuesAsync()
    {
        await using WaveMpDbContext db = CreateDbContext();
        return await db.LibraryIssues.AsNoTracking().ToListAsync();
    }

    /// <summary>
    /// Rows of the queue for the wait of a song, due now or later.
    /// </summary>
    private sealed class AutoOrganizeEntryRowFactory(DateTimeOffset now)
    {
        public Data.Projections.AutoOrganizeEntryRow Due(AutoOrganizeWaitReason? reason = null)
        {
            return Row(now, reason);
        }

        public Data.Projections.AutoOrganizeEntryRow Later()
        {
            return Row(now + TimeSpan.FromSeconds(1), AutoOrganizeWaitReason.Playing);
        }

        private Data.Projections.AutoOrganizeEntryRow Row(DateTimeOffset dueAt, AutoOrganizeWaitReason? reason)
        {
            return new Data.Projections.AutoOrganizeEntryRow(
                Guid.NewGuid(),
                "Song",
                null,
                null,
                Guid.NewGuid(),
                "Music",
                "Inbox",
                "Song",
                AutoOrganizeTrigger.MetadataEdit,
                now,
                now,
                dueAt,
                reason,
                null);
        }
    }
}
