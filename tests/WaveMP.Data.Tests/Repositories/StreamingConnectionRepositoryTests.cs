using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Data.Tests.Repositories;

[TestFixture]
[Category("Integration")]
public class StreamingConnectionRepositoryTests : LibraryDatabaseTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    protected override string DatabaseName => "wavemp_tests_data_streaming_connections";

    [SetUp]
    public async Task ClearConnectionsAsync()
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        await dbContext.StreamingConnections.ExecuteDeleteAsync();
    }

    [Test]
    public async Task SaveAsync_SameProfileTwice_KeepsOneConnectionWithTheNewValues()
    {
        User user = await AddUserAsync();
        StreamingConnection first = await CreateRepository().SaveAsync(Connection(user, "first", "Anna"));

        StreamingConnection second = await CreateRepository().SaveAsync(
            Connection(user, "second", "Anna B.", premium: false));

        second.Id.Should().Be(first.Id);
        StreamingConnection stored = (await CreateRepository().FindAsync(user.Id, StreamingService.Spotify))!;
        stored.ProtectedCredential.Should().Be("second");
        stored.AccountName.Should().Be("Anna B.");
        stored.Premium.Should().BeFalse();
        stored.Status.Should().Be(StreamingConnectionStatus.Active);
    }

    [Test]
    public async Task FindAsync_OtherProfile_SeesNothingOfIt()
    {
        User user = await AddUserAsync();
        User other = await AddUserAsync();
        await CreateRepository().SaveAsync(Connection(user, "secret", "Anna"));

        (await CreateRepository().FindAsync(other.Id, StreamingService.Spotify)).Should().BeNull();
        (await CreateRepository().DeleteAsync(other.Id, StreamingService.Spotify)).Should().BeFalse();
        (await CreateRepository().FindAsync(user.Id, StreamingService.Spotify)).Should().NotBeNull();
    }

    [Test]
    public async Task SaveAsync_UnknownProfile_Throws()
    {
        User ghost = new()
        {
            Id = Guid.NewGuid(),
            Name = "Ghost",
            NormalizedName = "GHOST",
            Initials = "G",
            Color = "#000000",
            Role = UserRole.User,
            IsBuiltIn = false,
            CreatedAt = _now,
        };

        Func<Task> save = () => CreateRepository().SaveAsync(Connection(ghost, "x", "Ghost"));

        await save.Should().ThrowAsync<UserNotFoundException>();
    }

    [Test]
    public async Task SetStatusCredentialAndAccount_ChangeOnlyTheirConnection()
    {
        User user = await AddUserAsync();
        User other = await AddUserAsync();
        StreamingConnection connection = await CreateRepository().SaveAsync(Connection(user, "old", "Anna"));
        await CreateRepository().SaveAsync(Connection(other, "other", "Ben"));

        await CreateRepository().SetStatusAsync(connection.Id, StreamingConnectionStatus.AuthorizationFailed);
        (await CreateRepository().FindAsync(user.Id, StreamingService.Spotify))!.Status
            .Should().Be(StreamingConnectionStatus.AuthorizationFailed);

        await CreateRepository().SetCredentialAsync(connection.Id, "new");
        await CreateRepository().SetAccountAsync(connection.Id, "Anna C.", premium: false);

        StreamingConnection stored = (await CreateRepository().FindAsync(user.Id, StreamingService.Spotify))!;
        stored.ProtectedCredential.Should().Be("new");
        stored.AccountName.Should().Be("Anna C.");
        stored.Premium.Should().BeFalse();
        stored.Status.Should().Be(StreamingConnectionStatus.Active);
        StreamingConnection untouched = (await CreateRepository().FindAsync(other.Id, StreamingService.Spotify))!;
        untouched.ProtectedCredential.Should().Be("other");
        untouched.AccountName.Should().Be("Ben");
    }

    [Test]
    public async Task DeleteProfile_RemovesItsConnectionOnly()
    {
        User user = await AddUserAsync();
        User other = await AddUserAsync();
        await CreateRepository().SaveAsync(Connection(user, "user", "Anna"));
        await CreateRepository().SaveAsync(Connection(other, "other", "Ben"));

        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            await dbContext.Users.Where(stored => stored.Id == user.Id).ExecuteDeleteAsync();
        }

        (await CreateRepository().FindAsync(user.Id, StreamingService.Spotify)).Should().BeNull();
        (await CreateRepository().FindAsync(other.Id, StreamingService.Spotify)).Should().NotBeNull();
    }

    [Test]
    public async Task DeleteAsync_Connected_RemovesItOnce()
    {
        User user = await AddUserAsync();
        await CreateRepository().SaveAsync(Connection(user, "user", "Anna"));

        (await CreateRepository().DeleteAsync(user.Id, StreamingService.Spotify)).Should().BeTrue();
        (await CreateRepository().DeleteAsync(user.Id, StreamingService.Spotify)).Should().BeFalse();
    }

    private static StreamingConnection Connection(User user, string credential, string name, bool premium = true)
    {
        return new StreamingConnection
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            Service = StreamingService.Spotify,
            AccountName = name,
            Premium = premium,
            ProtectedCredential = credential,
            Status = StreamingConnectionStatus.Active,
            ConnectedAt = _now,
        };
    }

    private StreamingConnectionRepository CreateRepository()
    {
        return new StreamingConnectionRepository(CreateDbContext());
    }

    private async Task<User> AddUserAsync()
    {
        string name = "Owner " + Guid.NewGuid().ToString("N")[..8];
        User user = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Initials = "O",
            Color = "#336699",
            Role = UserRole.User,
            IsBuiltIn = false,
            CreatedAt = _now,
        };
        await using WaveMpDbContext dbContext = CreateDbContext();
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user;
    }
}
