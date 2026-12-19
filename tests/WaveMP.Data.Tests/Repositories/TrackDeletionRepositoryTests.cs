using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// The song as the admin deletes it or files of it: its files, the data of the profiles that goes with it, and its
/// removal from the library.
/// </summary>
[TestFixture]
[Category("Integration")]
public class TrackDeletionRepositoryTests : LibraryDatabaseTests
{
    protected override string DatabaseName => "wavemp_tests_data_track_deletions";

    [Test]
    public async Task GetAsync_SongWithData_ReturnsItsFilesAndCountsOfAllProfiles()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        await SeedDataAsync(library.Closing);

        TrackDeletionTarget target = (await CreateRepository().GetAsync(library.Closing.Id))!;

        (target.TrackId, target.SourceId, target.DirectoryPath)
            .Should().Be((library.Closing.Id, library.Closing.SourceId, library.Closing.DirectoryPath));
        target.Files.Select(file => (file.RelativePath, file.Kind, file.Size)).Should().Equal(
            ("Alpha Band/First Album/02 - Closing.flac", MediaFileKind.Audio, 9000L),
            ("Alpha Band/First Album/02 - Closing.jpg", MediaFileKind.Image, 500L),
            ("Alpha Band/First Album/02 - Closing.mkv", MediaFileKind.Video, 20000L),
            ("Alpha Band/First Album/02 - Closing.mp3", MediaFileKind.Audio, 3000L));
        (target.Plays, target.Ratings, target.PlaylistEntries, target.Favorites).Should().Be((3, 2, 2, 1));
    }

    [Test]
    public async Task GetAsync_UnknownSong_ReturnsNull()
    {
        await SeedStandardLibraryAsync();

        (await CreateRepository().GetAsync(Guid.NewGuid())).Should().BeNull();
    }

    [Test]
    public async Task DeleteTrackAsync_Song_RemovesItWithItsDataAndKeepsItsFilesWithoutSong()
    {
        StandardLibrary library = await SeedStandardLibraryAsync();
        await SeedDataAsync(library.Closing);
        await SeedDataAsync(library.Opening);

        bool deleted = await CreateRepository().DeleteTrackAsync(library.Closing.Id);

        deleted.Should().BeTrue();
        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.Tracks.AnyAsync(track => track.Id == library.Closing.Id)).Should().BeFalse();
        (await dbContext.PlayHistory.CountAsync(play => play.TrackId == library.Closing.Id)).Should().Be(0);
        (await dbContext.TrackRatings.CountAsync(rating => rating.TrackId == library.Closing.Id)).Should().Be(0);
        (await dbContext.PlaylistEntries.CountAsync(entry => entry.TrackId == library.Closing.Id)).Should().Be(0);
        (await dbContext.Favorites.CountAsync(favorite => favorite.TrackId == library.Closing.Id)).Should().Be(0);
        (await dbContext.MediaFiles.CountAsync(file => file.RelativePath.Contains("Closing") && file.TrackId == null))
            .Should().Be(4);
        (await CreateRepository().GetAsync(library.Opening.Id))!.Plays.Should().Be(3);
        (await CreateRepository().DeleteTrackAsync(library.Closing.Id)).Should().BeFalse();
    }

    private TrackDeletionRepository CreateRepository()
    {
        return new TrackDeletionRepository(CreateDbContext());
    }

    /// <summary>
    /// Three plays, two ratings, two playlist entries and one favorite of two profiles.
    /// </summary>
    private async Task SeedDataAsync(Track track)
    {
        LibrarySeed seed = new();
        User first = seed.User();
        User second = seed.User();
        seed.Play(first, track, LibrarySeed.DefaultTime);
        seed.Play(first, track, LibrarySeed.DefaultTime.AddHours(1));
        seed.Play(second, track, LibrarySeed.DefaultTime.AddHours(2));
        seed.Rating(first, track, 5);
        seed.Rating(second, track, 3);
        seed.Playlist(first, "Mix", track, track);
        seed.Favorite(second, track);
        await SaveAsync(seed);
    }
}
