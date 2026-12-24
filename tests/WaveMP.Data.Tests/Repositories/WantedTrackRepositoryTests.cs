using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class WantedTrackRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _start = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_wanted_tracks";

    [SetUp]
    public async Task ClearWantedTracksAsync()
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlRawAsync("TRUNCATE wanted_tracks, playlists, users CASCADE");
    }

    [Test]
    public async Task CreateImportedAsync_TracksAndWantedSongs_KeepsTheirOrderAndCountsOnlyTracks()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync("Anna");
        WantedTrack wanted = NewWanted("Not Here", "Alpha Band");

        Playlist playlist = await ImportAsync(
            user,
            "Imported",
            [wanted],
            Track(library.Opening.Id),
            Wanted(wanted.Id),
            Track(library.Ballad.Id),
            Wanted(wanted.Id));

        IReadOnlyList<PlaylistEntryRow> entries = await EntriesAsync(user, playlist);
        entries.Select(entry => (entry.Position, entry.TrackId, entry.WantedTrackId)).Should().Equal(
            (0, library.Opening.Id, null),
            (1, null, wanted.Id),
            (2, library.Ballad.Id, null),
            (3, null, wanted.Id));
        PlaylistRow row = (await new PlaylistRepository(CreateDbContext()).FindAsync(user.Id, playlist.Id))!;
        row.TrackCount.Should().Be(2);
        row.WantedCount.Should().Be(2);
        row.DurationMilliseconds.Should().Be(TimeSpan.FromMinutes(8).TotalMilliseconds);
    }

    [Test]
    public async Task CreateImportedAsync_ExistingWantedSongOfAnotherProfile_RefersToIt()
    {
        User anna = await AddUserAsync("Anna");
        User ben = await AddUserAsync("Ben");
        WantedTrack wanted = NewWanted("Shared Wish", "Gamma");
        await ImportAsync(anna, "Anna", [wanted], Wanted(wanted.Id));

        Playlist playlist = await ImportAsync(ben, "Ben", [], Wanted(wanted.Id));

        (await EntriesAsync(ben, playlist)).Single().WantedTrackId.Should().Be(wanted.Id);
        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.WantedTracks.CountAsync()).Should().Be(1);
    }

    [Test]
    public async Task CreateImportedAsync_WantedSongRemovedMeanwhile_ReturnsTrackNotFoundAndCreatesNothing()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync("Anna");

        PlaylistEntryChange change = await new PlaylistRepository(CreateDbContext()).CreateImportedAsync(
            [new PlaylistImport(NewPlaylist(user, "Broken"), [Track(library.Opening.Id), Wanted(Guid.NewGuid())])],
            []);

        change.Status.Should().Be(PlaylistEntryChangeStatus.TrackNotFound);
        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.Playlists.CountAsync()).Should().Be(0);
        (await dbContext.PlaylistEntries.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task CreateImportedAsync_PlaylistOfTheSameSource_IsUpdatedAndKeepsTheEntriesOfItsSongs()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync("Anna");
        WantedTrack wanted = NewWanted("Not Here", "Alpha Band");
        Playlist first = NewPlaylist(user, "Road Trip", PlaylistSource.Spotify, "list1");
        (await new PlaylistRepository(CreateDbContext()).CreateImportedAsync(
                [new PlaylistImport(first, [Track(library.Opening.Id), Wanted(wanted.Id), Track(library.Ballad.Id)])],
                [wanted]))
            .Status.Should().Be(PlaylistEntryChangeStatus.Done);
        IReadOnlyList<PlaylistEntryRow> before = await EntriesAsync(user, first);
        DateTimeOffset later = _start.AddDays(1);
        Playlist update = NewPlaylist(user, "Road Trip 2", PlaylistSource.Spotify, "list1");
        update.Id = first.Id;
        update.UpdatedAt = later;

        PlaylistEntryChange change = await new PlaylistRepository(CreateDbContext()).CreateImportedAsync(
            [new PlaylistImport(update, [Track(library.Ballad.Id), Track(library.Duet.Id), Wanted(wanted.Id)], true)],
            []);

        change.Status.Should().Be(PlaylistEntryChangeStatus.Done);
        IReadOnlyList<PlaylistEntryRow> after = await EntriesAsync(user, first);
        after.Select(entry => (entry.Position, entry.TrackId, entry.WantedTrackId)).Should().Equal(
            (0, library.Ballad.Id, null),
            (1, library.Duet.Id, null),
            (2, null, wanted.Id));
        after[0].Id.Should().Be(before[2].Id);
        after[0].AddedAt.Should().Be(_start);
        after[1].AddedAt.Should().Be(later);
        after[2].Id.Should().Be(before[1].Id);
        await using WaveMpDbContext dbContext = CreateDbContext();
        Playlist stored = await dbContext.Playlists.SingleAsync();
        stored.Should().BeEquivalentTo(new { Name = "Road Trip 2", UpdatedAt = later, CreatedAt = _start });
        (await dbContext.PlaylistEntries.CountAsync()).Should().Be(3);
    }

    [Test]
    public async Task CreateImportedAsync_PlaylistToUpdateGoneOrSourceTakenMeanwhile_ReturnsPlaylistNotFound()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync("Anna");
        WantedTrack wanted = NewWanted("Not Here", "Alpha Band");
        await ImportAsync(user, "Taken", [], PlaylistSource.AppleMusic, "p.taken", Track(library.Opening.Id));
        Playlist gone = NewPlaylist(user, "Gone", PlaylistSource.AppleMusic, "p.gone");
        Playlist taken = NewPlaylist(user, "Taken again", PlaylistSource.AppleMusic, "p.taken");

        PlaylistEntryChange replaced = await new PlaylistRepository(CreateDbContext()).CreateImportedAsync(
            [new PlaylistImport(gone, [Wanted(wanted.Id)], true)],
            [wanted]);
        PlaylistEntryChange created = await new PlaylistRepository(CreateDbContext()).CreateImportedAsync(
            [new PlaylistImport(taken, [Track(library.Ballad.Id)])],
            []);

        replaced.Status.Should().Be(PlaylistEntryChangeStatus.PlaylistNotFound);
        created.Status.Should().Be(PlaylistEntryChangeStatus.PlaylistNotFound);
        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.Playlists.Select(playlist => playlist.Name).ToListAsync()).Should().Equal("Taken");
        (await dbContext.WantedTracks.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task ListLinkedAsync_SourceIds_ReturnsThePlaylistsOfTheUserAndService()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User anna = await AddUserAsync("Anna");
        User ben = await AddUserAsync("Ben");
        Playlist mine = await ImportAsync(anna, "Mine", [], PlaylistSource.Spotify, "a", Track(library.Opening.Id));
        await ImportAsync(anna, "Apple", [], PlaylistSource.AppleMusic, "a", Track(library.Opening.Id));
        await ImportAsync(ben, "Ben", [], PlaylistSource.Spotify, "a", Track(library.Opening.Id));
        await ImportAsync(anna, "File", [], Track(library.Opening.Id));

        IReadOnlyList<LinkedPlaylistRow> linked = await new PlaylistRepository(CreateDbContext())
            .ListLinkedAsync(anna.Id, PlaylistSource.Spotify, ["a", "b"]);

        linked.Should().Equal(new LinkedPlaylistRow(mine.Id, "Mine", PlaylistSource.Spotify, "a"));
    }

    [Test]
    public async Task PlaylistEntry_WithoutTrackAndWantedSongOrWithBoth_IsRejected()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync("Anna");
        WantedTrack wanted = NewWanted("Both", "Alpha Band");
        Playlist playlist = await ImportAsync(user, "Imported", [wanted], Wanted(wanted.Id));

        (Guid?, Guid?)[] invalid = [(null, null), (library.Opening.Id, wanted.Id)];
        foreach ((Guid? trackId, Guid? wantedId) in invalid)
        {
            await using WaveMpDbContext dbContext = CreateDbContext();
            dbContext.PlaylistEntries.Add(new PlaylistEntry
            {
                Id = Guid.CreateVersion7(),
                PlaylistId = playlist.Id,
                TrackId = trackId,
                WantedTrackId = wantedId,
                Position = 1,
                AddedAt = _start,
            });
            Func<Task> save = () => dbContext.SaveChangesAsync();
            (await save.Should().ThrowAsync<DbUpdateException>()).WithInnerException<PostgresException>();
        }
    }

    [Test]
    public async Task AttachAsync_GivesEveryEntryToTheTrackAtItsPositionAndRemovesTheWantedSong()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User anna = await AddUserAsync("Anna");
        User ben = await AddUserAsync("Ben");
        WantedTrack wanted = NewWanted("Openin", "Alpha Band");
        Playlist first = await ImportAsync(
            anna,
            "First",
            [wanted],
            Track(library.Ballad.Id),
            Wanted(wanted.Id),
            Wanted(wanted.Id));
        Playlist second = await ImportAsync(ben, "Second", [], Wanted(wanted.Id), Track(library.Ballad.Id));
        IReadOnlyList<PlaylistEntryRow> before = await EntriesAsync(anna, first);
        await AddMatchesAsync(new WantedTrackMatchRow(wanted.Id, library.Opening.Id, 80, _start));
        DateTimeOffset now = _start.AddHours(1);

        WantedTrackAttachStatus status = await CreateRepository().AttachAsync(wanted.Id, library.Opening.Id, now);

        status.Should().Be(WantedTrackAttachStatus.Attached);
        IReadOnlyList<PlaylistEntryRow> after = await EntriesAsync(anna, first);
        after.Select(entry => (entry.Id, entry.Position, entry.AddedAt)).Should()
            .Equal(before.Select(entry => (entry.Id, entry.Position, entry.AddedAt)));
        after.Select(entry => entry.TrackId).Should().Equal(library.Ballad.Id, library.Opening.Id, library.Opening.Id);
        after.Should().OnlyContain(entry => entry.WantedTrackId == null);
        (await EntriesAsync(ben, second)).Select(entry => entry.TrackId).Should()
            .Equal(library.Opening.Id, library.Ballad.Id);
        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.WantedTracks.CountAsync()).Should().Be(0);
        (await dbContext.WantedTrackMatches.CountAsync()).Should().Be(0);
        (await dbContext.Playlists.Select(playlist => playlist.UpdatedAt).ToListAsync())
            .Should().AllBeEquivalentTo(now);
    }

    [Test]
    public async Task AttachAsync_UnknownTrackOrWantedSong_ChangesNothing()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync("Anna");
        WantedTrack wanted = NewWanted("Stays", "Alpha Band");
        Playlist playlist = await ImportAsync(user, "Imported", [wanted], Wanted(wanted.Id));

        (await CreateRepository().AttachAsync(wanted.Id, Guid.NewGuid(), _start))
            .Should().Be(WantedTrackAttachStatus.TrackNotFound);
        (await CreateRepository().AttachAsync(Guid.NewGuid(), library.Opening.Id, _start))
            .Should().Be(WantedTrackAttachStatus.WantedTrackNotFound);

        (await EntriesAsync(user, playlist)).Single().WantedTrackId.Should().Be(wanted.Id);
    }

    [Test]
    public async Task AttachTracksWithTheirIdsAsync_TrackWithTheIdOfAWantedSong_AttachesItOnceAlsoWhenRunAgain()
    {
        User user = await AddUserAsync("Anna");
        WantedTrack wanted = NewWanted("Arrives Later", "Alpha Band");
        WantedTrack other = NewWanted("Still Missing", "Alpha Band");
        Playlist playlist = await ImportAsync(user, "Imported", [wanted, other], Wanted(wanted.Id), Wanted(other.Id));

        // A scan created the track of the file with the id of the wanted song, then stopped before attaching it.
        LibrarySeed seed = new();
        Track track = seed.Track("Arrives Later", seed.Artist("Alpha Band"));
        track.Id = wanted.Id;
        await SaveAsync(seed);

        (await CreateRepository().AttachTracksWithTheirIdsAsync(_start)).Should().Be(1);
        (await CreateRepository().AttachTracksWithTheirIdsAsync(_start)).Should().Be(0);

        (await EntriesAsync(user, playlist)).Select(entry => (entry.TrackId, entry.WantedTrackId)).Should()
            .Equal((wanted.Id, null), (null, other.Id));
        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.WantedTracks.Select(candidate => candidate.Id).ToListAsync()).Should().Equal(other.Id);
    }

    [Test]
    public async Task AddMatchesAsync_KnownPairsAndGoneSongs_AreSkippedAndDismissedPairsStayDismissed()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User user = await AddUserAsync("Anna");
        WantedTrack wanted = NewWanted("Openin", "Alpha Band");
        await ImportAsync(user, "Imported", [wanted], Wanted(wanted.Id));
        WantedTrackMatchRow opening = new(wanted.Id, library.Opening.Id, 80, _start);
        WantedTrackMatchRow closing = new(wanted.Id, library.Closing.Id, 60, _start);

        (await CreateRepository().AddMatchesAsync([opening, closing, closing])).Should().Be(2);
        (await CreateRepository().DismissMatchAsync(wanted.Id, library.Closing.Id, _start)).Should().BeTrue();
        int added = await CreateRepository().AddMatchesAsync(
        [
            opening,
            closing,
            new WantedTrackMatchRow(Guid.NewGuid(), library.Opening.Id, 90, _start),
            new WantedTrackMatchRow(wanted.Id, Guid.NewGuid(), 90, _start),
        ]);

        added.Should().Be(0);
        WantedTrackListItem item = (await CreateRepository().FindAsync(wanted.Id))!;
        item.Matches.Select(match => match.TrackId).Should().Equal(library.Opening.Id);
        (await CreateRepository().CountMatchesOfTracksAsync([library.Opening.Id, library.Closing.Id]))
            .Should().BeEquivalentTo(new Dictionary<Guid, int> { [library.Opening.Id] = 1 });
        (await CreateRepository().DismissMatchAsync(wanted.Id, library.Ballad.Id, _start)).Should().BeFalse();
    }

    [Test]
    public async Task ListAsync_ByState_ListsWishesOfEveryProfileAndLeavesOutSongsNoPlaylistWants()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        User anna = await AddUserAsync("Anna");
        User ben = await AddUserAsync("Ben");
        WantedTrack wanted = NewWanted("Wanted Song", "Alpha Band", _start);
        WantedTrack declined = NewWanted("Declined Song", "Beta Singer", _start.AddMinutes(1));
        WantedTrack orphan = NewWanted("Orphan Song", "Gamma", _start.AddMinutes(2));
        await ImportAsync(anna, "Anna's", [wanted, declined, orphan], Wanted(wanted.Id), Wanted(declined.Id));
        Playlist bens = await ImportAsync(ben, "Ben's", [], Wanted(wanted.Id), Wanted(wanted.Id));
        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.PlaylistEntries.Where(entry => entry.WantedTrackId == orphan.Id).ExecuteDeleteAsync();
        }

        (await CreateRepository().SetDeclinedAsync(declined.Id, _start.AddHours(1), anna.Id)).Should().BeTrue();
        (await CreateRepository().SetDeclinedAsync(declined.Id, _start.AddHours(2), ben.Id)).Should().BeTrue();
        await AddMatchesAsync(new WantedTrackMatchRow(wanted.Id, library.Opening.Id, 70, _start));

        Page<WantedTrackListItem> open = await CreateRepository().ListAsync(new(WantedTrackState.Wanted, 0, 10));
        open.Items.Select(item => item.Track.Title).Should().Equal("Wanted Song");
        open.Items[0].Wishes.Select(wish => (wish.UserName, wish.PlaylistName)).Should()
            .BeEquivalentTo([("Anna", "Anna's"), ("Ben", "Ben's")]);
        open.Items[0].Wishes.Single(wish => wish.PlaylistId == bens.Id).AddedAt.Should().Be(bens.CreatedAt);
        Page<WantedTrackListItem> declinedPage = await CreateRepository().ListAsync(
            new(WantedTrackState.Declined, 0, 10));
        declinedPage.Items.Single().Track.DeclinedAt.Should().Be(_start.AddHours(1));
        (await CreateRepository().ListAsync(new(WantedTrackState.PossibleMatches, 0, 10))).Items
            .Select(item => item.Track.Id).Should().Equal(wanted.Id);
        (await CreateRepository().ListAsync(new(WantedTrackState.Wanted, 0, 10, Search: "wanted s"))).Total
            .Should().Be(1);
        (await CreateRepository().ListAsync(
                new(WantedTrackState.Wanted, 0, 10, MatchTrackId: library.Ballad.Id))).Total
            .Should().Be(0);

        (await CreateRepository().DeleteOrphansAsync()).Should().Be(1);
        (await CreateRepository().DeleteOrphansAsync()).Should().Be(0);
        (await CreateRepository().SetDeclinedAsync(declined.Id, null, null)).Should().BeTrue();
        (await CreateRepository().ListAsync(new(WantedTrackState.Wanted, 0, 10))).Total.Should().Be(2);
    }

    [Test]
    public async Task ListLibrarySongsAsync_ByTitleOrArtist_ReturnsTheSongsWithTheirArtistsAndAlbum()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();

        IReadOnlyList<LibrarySongRow> byTitle = await CreateRepository().ListLibrarySongsAsync(["ballad"], []);
        IReadOnlyList<LibrarySongRow> byArtist = await CreateRepository().ListLibrarySongsAsync([], ["guestst"]);
        IReadOnlyList<LibrarySongRow> byGuest = await CreateRepository().ListLibrarySongsAsync([], ["gueststar"]);

        byTitle.Should().ContainSingle().Which.Should().BeEquivalentTo(new LibrarySongRow(
            library.Ballad.Id,
            "Ballad",
            ["Beta Singer"],
            "Second Album",
            TimeSpan.FromMinutes(5),
            true));
        byArtist.Should().BeEmpty();
        byGuest.Select(song => song.TrackId).Should().BeEquivalentTo([library.Duet.Id, library.LooseSong.Id]);
        (await CreateRepository().ListTrackFilesByNamesAsync(["01 - opening.MP3"])).Should()
            .Equal(new LibraryFileRow(library.Opening.Id, "Alpha Band/First Album/01 - Opening.mp3"));
    }

    private IWantedTrackRepository CreateRepository()
    {
        return new WantedTrackRepository(CreateDbContext());
    }

    private async Task AddMatchesAsync(params WantedTrackMatchRow[] matches)
    {
        (await CreateRepository().AddMatchesAsync(matches)).Should().Be(matches.Length);
    }

    private Task<Playlist> ImportAsync(
        User user,
        string name,
        IReadOnlyList<WantedTrack> newWanted,
        params PlaylistImportEntry[] entries)
    {
        return ImportAsync(user, name, newWanted, null, null, entries);
    }

    private async Task<Playlist> ImportAsync(
        User user,
        string name,
        IReadOnlyList<WantedTrack> newWanted,
        PlaylistSource? source,
        string? sourceId,
        params PlaylistImportEntry[] entries)
    {
        Playlist playlist = NewPlaylist(user, name, source, sourceId);
        PlaylistEntryChange change = await new PlaylistRepository(CreateDbContext()).CreateImportedAsync(
            [new PlaylistImport(playlist, entries)],
            newWanted);
        change.Status.Should().Be(PlaylistEntryChangeStatus.Done);
        return playlist;
    }

    private async Task<IReadOnlyList<PlaylistEntryRow>> EntriesAsync(User user, Playlist playlist)
    {
        Page<PlaylistEntryRow>? page = await new PlaylistRepository(CreateDbContext()).ListEntriesAsync(
            new PlaylistEntryListQuery(user.Id, playlist.Id, 0, 100));
        return page!.Items;
    }

    private static PlaylistImportEntry Track(Guid trackId)
    {
        return new PlaylistImportEntry(trackId, null);
    }

    private static PlaylistImportEntry Wanted(Guid wantedTrackId)
    {
        return new PlaylistImportEntry(null, wantedTrackId);
    }

    private static WantedTrack NewWanted(string title, string artist, DateTimeOffset? createdAt = null)
    {
        return new WantedTrack
        {
            Id = Guid.CreateVersion7(),
            Title = title,
            Artist = artist,
            TitleKey = title.Replace(" ", "", StringComparison.Ordinal).ToLowerInvariant(),
            ArtistKey = artist.Replace(" ", "", StringComparison.Ordinal).ToLowerInvariant(),
            CreatedAt = createdAt ?? _start,
        };
    }

    private static Playlist NewPlaylist(
        User user,
        string name,
        PlaylistSource? source = null,
        string? sourceId = null)
    {
        return new Playlist
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Source = source,
            SourceId = sourceId,
            CreatedAt = _start,
            UpdatedAt = _start,
        };
    }

    private async Task<User> AddUserAsync(string name)
    {
        User user = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Initials = name[..1],
            Color = "#336699",
            Role = UserRole.User,
            IsBuiltIn = false,
            CreatedAt = _start,
        };
        await using WaveMpDbContext dbContext = CreateDbContext();
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user;
    }
}
