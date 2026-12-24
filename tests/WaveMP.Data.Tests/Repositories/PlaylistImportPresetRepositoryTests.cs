using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class PlaylistImportPresetRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _start = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_playlist_import_presets";

    [Test]
    public async Task AddAsync_ExistingUser_StoresThePresetWithItsColumns()
    {
        User user = await AddUserAsync();
        PlaylistImportPreset preset = NewPreset(user.Id, "Mine");

        bool added = await CreateRepository().AddAsync(preset, maxPresetsPerUser: 5);

        added.Should().BeTrue();
        PlaylistImportPreset found = (await CreateRepository().FindAsync(preset.Id, user.Id))!;
        found.Name.Should().Be("Mine");
        found.Delimiter.Should().Be("Semicolon");
        found.HasHeader.Should().BeTrue();
        found.Columns.Should().Equal(
            new PlaylistImportPresetColumn { Field = "Title", Name = "Song" },
            new PlaylistImportPresetColumn { Field = "Artists", Name = "Band" });
        (await CreateRepository().FindAsync(preset.Id, Guid.CreateVersion7())).Should().BeNull();
    }

    [Test]
    public async Task AddAsync_UserAtTheLimit_AddsNothing()
    {
        User user = await AddUserAsync();
        await CreateRepository().AddAsync(NewPreset(user.Id, "First"), maxPresetsPerUser: 1);
        PlaylistImportPreset second = NewPreset(user.Id, "Second");

        bool added = await CreateRepository().AddAsync(second, maxPresetsPerUser: 1);

        added.Should().BeFalse();
        (await CreateRepository().FindAsync(second.Id, user.Id)).Should().BeNull();
    }

    [Test]
    public async Task AddAsync_DeletedUser_ThrowsUserNotFound()
    {
        User user = await AddUserAsync();
        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.Users.Where(candidate => candidate.Id == user.Id).ExecuteDeleteAsync();
        }

        Func<Task> add = () => CreateRepository().AddAsync(NewPreset(user.Id, "x"), maxPresetsPerUser: 5);

        (await add.Should().ThrowAsync<UserNotFoundException>()).Which.UserId.Should().Be(user.Id);
    }

    [Test]
    public async Task ListAsync_PresetsOfTheUser_ByName()
    {
        User user = await AddUserAsync();
        User other = await AddUserAsync("Other");
        await CreateRepository().AddAsync(NewPreset(user.Id, "Zeta"), maxPresetsPerUser: 5);
        await CreateRepository().AddAsync(NewPreset(user.Id, "Alpha"), maxPresetsPerUser: 5);
        await CreateRepository().AddAsync(NewPreset(other.Id, "Beta"), maxPresetsPerUser: 5);

        IReadOnlyList<PlaylistImportPreset> presets = await CreateRepository().ListAsync(user.Id);

        presets.Select(preset => preset.Name).Should().Equal("Alpha", "Zeta");
    }

    [Test]
    public async Task DeleteAsync_PresetOfTheUser_RemovesItOnlyForItsUser()
    {
        User user = await AddUserAsync();
        PlaylistImportPreset preset = NewPreset(user.Id, "Mine");
        await CreateRepository().AddAsync(preset, maxPresetsPerUser: 5);

        (await CreateRepository().DeleteAsync(preset.Id, Guid.CreateVersion7())).Should().BeFalse();
        (await CreateRepository().DeleteAsync(preset.Id, user.Id)).Should().BeTrue();
        (await CreateRepository().FindAsync(preset.Id, user.Id)).Should().BeNull();
    }

    [Test]
    public async Task DeletingTheUser_RemovesItsPresets()
    {
        User user = await AddUserAsync();
        PlaylistImportPreset preset = NewPreset(user.Id, "Mine");
        await CreateRepository().AddAsync(preset, maxPresetsPerUser: 5);

        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.Users.Where(candidate => candidate.Id == user.Id).ExecuteDeleteAsync();
        }

        await using WaveMpDbContext check = CreateDbContext();
        (await check.PlaylistImportPresets.AnyAsync(stored => stored.Id == preset.Id)).Should().BeFalse();
    }

    private static PlaylistImportPreset NewPreset(Guid userId, string name)
    {
        return new PlaylistImportPreset
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Name = name,
            Json = false,
            Delimiter = "Semicolon",
            HasHeader = true,
            Columns =
            [
                new PlaylistImportPresetColumn { Field = "Title", Name = "Song" },
                new PlaylistImportPresetColumn { Field = "Artists", Name = "Band" },
            ],
            CreatedAt = _start,
        };
    }

    private PlaylistImportPresetRepository CreateRepository()
    {
        return new PlaylistImportPresetRepository(CreateDbContext());
    }

    private async Task<User> AddUserAsync(string? name = null)
    {
        LibrarySeed seed = new();
        User user = seed.User(name);
        await SaveAsync(seed);
        return user;
    }
}
